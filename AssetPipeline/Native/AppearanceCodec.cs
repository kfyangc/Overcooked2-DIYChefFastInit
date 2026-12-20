using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace OC2DIYChef
{
    internal static class AppearanceCodec
    {
        internal const int MaxEdge = 2048;
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int CheckOpaque(IntPtr pixels, int length);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int EncodeBlocks(IntPtr pixels, int w, int h, IntPtr output, int capacity, int block);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int Read([MarshalAs(UnmanagedType.LPWStr)] string path, IntPtr pixels, int size, out int w, out int h);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int Encode(IntPtr pixels, int w, int h, out IntPtr output);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void Release(IntPtr data);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int Decode(IntPtr bytes, int length, IntPtr pixels, int w, int h);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int Transform(IntPtr bytes, int length, IntPtr output, int capacity);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        static extern IntPtr GetProcAddress(IntPtr module, string name);
        static IntPtr module;
        static Read read;
        static Encode encode;
        static Release release;
        static Decode decode;
        static Transform pack, unpack;
        static CheckOpaque opaque;
        static EncodeBlocks blocks;

        static T Bind<T>(string name) where T : class
        {
            IntPtr address = GetProcAddress(module, name);
            if (address == IntPtr.Zero) throw new EntryPointNotFoundException(name);
            return Marshal.GetDelegateForFunctionPointer(address, typeof(T)) as T;
        }

        static string Digest(Stream source)
        {
            return BitConverter.ToString(AssetHash.Compute(source)).Replace("-", "");
        }

        internal static void Initialise(string directory)
        {
            if (unpack != null) return;
            if (IntPtr.Size != 4) throw new PlatformNotSupportedException();
            Directory.CreateDirectory(directory);
            var assembly = Assembly.GetExecutingAssembly();
            foreach (string license in new[] { "WebP", "Zstd", "rgbcx" })
                using (var source = assembly.GetManifestResourceStream("OC2DIYChef." + license + ".LICENSE"))
                using (var reader = new StreamReader(source))
                    File.WriteAllText(Path.Combine(directory, license + "-LICENSE.txt"), reader.ReadToEnd());

            using (var stream = assembly.GetManifestResourceStream("OC2DIYChef.Native.ChefCodec.x86"))
            {
                string hash = Digest(stream);
                string path = Path.GetFullPath(Path.Combine(directory, "chef-codec-" + hash.Substring(0, 16) + ".dll"));
                bool valid = false;
                if (File.Exists(path)) using (var input = File.OpenRead(path)) valid = Digest(input) == hash;
                if (!valid)
                {
                    string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        stream.Position = 0;
                        using (var output = File.Create(temp))
                        {
                            var bytes = new byte[65536];
                            int count;
                            while ((count = stream.Read(bytes, 0, bytes.Length)) > 0) output.Write(bytes, 0, count);
                        }
                        using (var input = File.OpenRead(temp))
                            if (Digest(input) != hash) throw new IOException("ChefCodec checksum");
                        if (File.Exists(path)) File.Replace(temp, path, null);
                        else File.Move(temp, path);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                }
                module = LoadLibraryEx(path, IntPtr.Zero, 8);
                if (module == IntPtr.Zero) throw new IOException("ChefCodec load error " + Marshal.GetLastWin32Error());
            }
            read = Bind<Read>("ReadPng");
            encode = Bind<Encode>("EncodeWebP");
            release = Bind<Release>("FreeWebP");
            decode = Bind<Decode>("DecodeWebP");
            opaque = Bind<CheckOpaque>("IsOpaque");
            blocks = Bind<EncodeBlocks>("EncodeDxt");
            pack = Bind<Transform>("Pack");
            unpack = Bind<Transform>("Unpack");
        }

        internal static void ReadPng(string file, NativePixelBuffer pixels, out int width, out int height)
        {
            if (read(file, pixels.Pointer, pixels.Length, out width, out height) != 1)
                throw new FormatException("Unsupported PNG " + file);
        }

        internal static byte[] WebP(NativePixelBuffer pixels, int width, int height)
        {
            if (checked(width * height * 4) > pixels.Length) throw new ArgumentException();
            IntPtr data;
            int length = encode(pixels.Pointer, width, height, out data);
            if (length <= 0) throw new FormatException("WebP encode");
            try
            {
                var result = new byte[length];
                Marshal.Copy(data, result, 0, length);
                return result;
            }
            finally { release(data); }
        }

        internal static NativePixelBuffer AllocatePixels(int width, int height, bool mips, Func<bool> pngCancelled = null)
        {
            if (width < 1 || height < 1 || width > MaxEdge || height > MaxEdge) throw new FormatException("WebP dimensions");
            int length = width * height * 4;
            int size = length;
            if (mips)
            {
                int w = width, h = height;
                while (w > 1 || h > 1)
                {
                    w = Math.Max(1, w / 2); h = Math.Max(1, h / 2);
                    size += w*h*4;
                }
            }
            var pixels = new NativePixelBuffer(size, pngCancelled);
            try
            {
                // Unity's raw upload requires a full chain even when Apply regenerates it.
                if (size > length)
                {
                    var zeros = new byte[65536];
                    for (int offset = length; offset < size; offset += zeros.Length)
                        Marshal.Copy(zeros, 0, NativePixelBuffer.Offset(pixels.Pointer, offset), Math.Min(size-offset, zeros.Length));
                }
                return pixels;
            }
            catch { pixels.Dispose(); throw; }
        }

        internal static unsafe NativePixelBuffer Pixels(byte[] webp, int width, int height, bool mips = false)
        {
            var pixels = AllocatePixels(width, height, mips);
            try
            {
                fixed (byte* address = webp)
                    if (decode((IntPtr)address, webp.Length, pixels.Pointer, width, height) != 1)
                        throw new FormatException("WebP decode");
                return pixels;
            }
            catch { pixels.Dispose(); throw; }
        }

        internal static bool IsOpaque(NativePixelBuffer rgba, int width, int height)
        {
            int length = checked(width * height * 4);
            if (length > rgba.Length) throw new ArgumentException();
            return opaque(rgba.Pointer, length) == 1;
        }

        // The encoder consumes the base layer as scratch for the smaller levels.
        internal static void EncodeDxt(NativePixelBuffer rgba, int width, int height, NativePixelBuffer output, int block)
        {
            if (checked(width * height * 4) > rgba.Length ||
                blocks(rgba.Pointer, width, height, output.Pointer, output.Length, block) != output.Length)
                throw new FormatException("DXT encode");
        }

        internal static unsafe byte[] Compress(byte[] bytes)
        {
            var result = new byte[checked(bytes.Length + bytes.Length / 128 + 1024)];
            int size;
            fixed (byte* input = bytes, output = result)
                size = pack((IntPtr)input, bytes.Length, (IntPtr)output, result.Length);
            if (size <= 0) throw new FormatException("Zstd encode");
            Array.Resize(ref result, size);
            return result;
        }

        internal static unsafe byte[] Decompress(byte[] bytes, int size)
        {
            if (size <= 0 || size > 32 * 1024 * 1024) throw new FormatException("Zstd length");
            var result = new byte[size];
            fixed (byte* input = bytes, output = result)
                if (unpack((IntPtr)input, bytes.Length, (IntPtr)output, size) != 1)
                    throw new FormatException("Zstd decode");
            return result;
        }
    }
}
