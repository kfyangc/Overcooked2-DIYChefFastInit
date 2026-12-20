using System;
using System.IO;
using UnityEngine;

namespace OC2DIYChef
{
    internal static class AppearanceTexture
    {
        // Populated on the Unity thread before any import workers are started.
        internal static bool Dxt1, Dxt5;
        static readonly object conversion = new object();

        // For a local cache miss, avoid Unity LoadImage on the render thread.
        // Hold the file open while WIC reads it so dimensions cannot change mid-read.
        internal static CachedTexture ReadOriginal(string path)
        {
            using (var file = File.OpenRead(path))
            {
                var header = new byte[24];
                if (file.Read(header, 0, header.Length) != header.Length ||
                    header[0] != 137 || header[1] != 80 || header[2] != 78 || header[3] != 71 ||
                    header[16] != 0 || header[17] != 0 || header[20] != 0 || header[21] != 0) return null;
                int w = header[18] * 256 + header[19], h = header[22] * 256 + header[23];
                if (w < 1 || h < 1 || w > AppearanceCodec.MaxEdge || h > AppearanceCodec.MaxEdge) return null;
                const int maxTemporary = 64 * 1024 * 1024;
                if (NativePixelBuffer.AllocatedBytes + (long)w * h * 8 > maxTemporary) return null;
                var pixels = AppearanceCodec.AllocatePixels(w, h, true);
                try
                {
                    int actualWidth, actualHeight;
                    AppearanceCodec.ReadPng(path, pixels, out actualWidth, out actualHeight);
                    if (actualWidth != w || actualHeight != h) return null;
                    // WIC rows start at the top. Unity raw textures start at the bottom.
                    int stride = w * 4;
                    var top = new byte[stride];
                    var bottom = new byte[stride];
                    for (int y = 0; y < h / 2; y++)
                    {
                        var a = NativePixelBuffer.Offset(pixels.Pointer, y * stride);
                        var b = NativePixelBuffer.Offset(pixels.Pointer, (h - y - 1) * stride);
                        System.Runtime.InteropServices.Marshal.Copy(a, top, 0, stride);
                        System.Runtime.InteropServices.Marshal.Copy(b, bottom, 0, stride);
                        System.Runtime.InteropServices.Marshal.Copy(top, 0, b, stride);
                        System.Runtime.InteropServices.Marshal.Copy(bottom, 0, a, stride);
                    }
                    var result = new CachedTexture { Width = w, Height = h, MipCount = 1,
                        Format = (int)TextureFormat.RGBA32, NativePixels = pixels };
                    pixels = null;
                    return result;
                }
                catch (FormatException) { return null; }
                finally { if (pixels != null) pixels.Dispose(); }
            }
        }

        internal static int Layout(int w, int h, int block, out int mips)
        {
            int length = 0;
            mips = 0;
            for (;;)
            {
                length += ((w+3)/4) * ((h+3)/4) * block;
                mips++;
                if (w == 1 && h == 1) return length;
                w = Math.Max(1, w/2);
                h = Math.Max(1, h/2);
            }
        }

        static void Cancel(Func<bool> cancelled)
        {
            if (cancelled != null && cancelled()) throw new OperationCanceledException();
        }

        internal static CachedTexture Load(byte[] webp, int w, int h, Func<bool> cancelled)
        {
            bool eligible = (Dxt1 || Dxt5) && w % 4 == 0 && h % 4 == 0;
            byte[] key = eligible && AssetDiskCache.Enabled ? AssetHash.Compute(webp) : null;
            if (key != null)
            {
                var hit = AssetDiskCache.ReadDxt(key, w, h, cancelled);
                if (hit != null) return hit;
            }
            // The foreground, upgrade and room workers share one cold conversion.
            // Hot reads never wait for the encoder.
            lock (conversion)
            {
                Cancel(cancelled);
                bool needChain = !eligible || !Dxt1 || !Dxt5;
                var rgba = AppearanceCodec.Pixels(webp, w, h, needChain);
                try
                {
                    Cancel(cancelled);
                    int block = eligible && AppearanceCodec.IsOpaque(rgba, w, h) ? 8 : 16;
                    if (!eligible || !(block == 8 ? Dxt1 : Dxt5))
                    {
                        var fallback = new CachedTexture { Width = w, Height = h, Format = (int)TextureFormat.RGBA32,
                            MipCount = 1, NativePixels = rgba };
                        rgba = null;
                        return fallback;
                    }
                    int mips;
                    int length = Layout(w, h, block, out mips);
                    var result = new CachedTexture { Width = w, Height = h, MipCount = mips,
                        Format = (int)(block == 8 ? TextureFormat.DXT1 : TextureFormat.DXT5),
                        NativePixels = new NativePixelBuffer(length) };
                    try
                    {
                        AppearanceCodec.EncodeDxt(rgba, w, h, result.NativePixels, block);
                        rgba.Dispose();
                        rgba = null;
                        Cancel(cancelled);
                        if (key != null) AssetDiskCache.WriteDxt(key, result);
                        return result;
                    }
                    catch { result.Dispose(); throw; }
                }
                finally { if (rgba != null) rgba.Dispose(); }
            }
        }
    }

    // Use the DHCF checksum and atomic writer, with a distinct kind for the
    // rgbcx level-4 chain. Never feed GPU blocks to the legacy LZ4 worker.
    internal static partial class AssetDiskCache
    {
        const int DxtKind = 3;

        internal static CachedTexture ReadDxt(byte[] key, int w, int h, Func<bool> cancelled)
        {
            string path = Path.Combine(Path.Combine(Root, "online"), BitConverter.ToString(key).Replace("-", "") + ".dxt");
            var texture = new CachedTexture { Width = w, Height = h };
            using (var input = OpenPath(path, key, DxtKind))
            {
                if (input == null) return null;
                try
                {
                    byte[] info = input.ReadCheckedBytes(12);
                    if (BitConverter.ToInt32(info, 0) != w || BitConverter.ToInt32(info, 4) != h) return null;
                    int block = BitConverter.ToInt32(info, 8);
                    if (!(block == 8 && AppearanceTexture.Dxt1 || block == 16 && AppearanceTexture.Dxt5)) return null;
                    int length = AppearanceTexture.Layout(w, h, block, out texture.MipCount);
                    if (input.BaseStream.Length - input.BaseStream.Position != length) return null;
                    texture.Format = (int)(block == 8 ? TextureFormat.DXT1 : TextureFormat.DXT5);
                    texture.NativePixels = input.ReadCheckedPixels(length, cancelled);
                    input.Verify();
                }
                catch (OperationCanceledException) { texture.Dispose(); throw; }
                catch (Exception ex) { texture.Dispose(); Warning(path, ex); return null; }
            }
            try { File.SetLastWriteTimeUtc(path, DateTime.UtcNow); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return texture;
        }

        internal static void WriteDxt(byte[] key, CachedTexture texture)
        {
            try
            {
                new OnlineCache(Root).StoreTexture(Convert.ToBase64String(key), PayloadOffset + 12 + texture.PixelLength,
                    path => WritePath(path, key, DxtKind, output =>
                    {
                        output.Write(texture.Width);
                        output.Write(texture.Height);
                        output.Write(texture.Format == (int)TextureFormat.DXT1 ? 8 : 16);
                        texture.NativePixels.WriteTo(output);
                    }));
            }
            catch (IOException ex) { Warning("DXT cache", ex); }
            catch (UnauthorizedAccessException ex) { Warning("DXT cache", ex); }
        }
    }
}
