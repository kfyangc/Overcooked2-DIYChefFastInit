using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;

namespace OC2DIYChef.Research
{
    public static class MonoCacheProbe
    {
        static void Report(string name, List<double> values)
        {
            values.Sort();
            Console.WriteLine("{0} n={1} medianMs={2:F2} p95Ms={3:F2}", name, values.Count,
                values[values.Count / 2], values[(int)Math.Ceiling(values.Count * .95) - 1]);
        }

        static unsafe void CheckAlpha(NativePixelBuffer source, NativePixelBuffer decoded, int w, int h)
        {
            byte* a = (byte*)source.Pointer;
            byte* b = (byte*)decoded.Pointer;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (a[4 * (y*w + x) + 3] != b[4 * ((h-1-y)*w + x) + 3])
                        throw new Exception("alpha or row order changed");
        }

        public static void Run()
        {
            string root = Environment.GetEnvironmentVariable("CHEF_SAMPLES");
            string output = Path.GetFullPath("artifacts/codec-probe");
            Directory.CreateDirectory(output);
            AssetHash.Warning = AssetDiskCache.Log = Console.WriteLine;
            AssetDiskCache.Root = output;
            AppearanceCodec.Initialise(output);
            if (!Lz4Codec.Initialise(output, Console.WriteLine)) throw new Exception("LZ4 unavailable");
            AssetDiskCache.BackgroundCompressionEnabled = false;
            var read = new List<double>();
            var write = new List<double>();
            var decode = new List<double>();
            var hot = new List<double>();
            var pack = new List<double>();
            var unpack = new List<double>();
            long total = 0, disk = 0;
            string path = Path.Combine(output, "sample.texture");
            Console.WriteLine("begin" + ProcessMemory.Read());
            foreach (string file in Directory.GetFiles(root, "t_*.png", SearchOption.AllDirectories))
            {
                int w, h;
                using (var pixels = new NativePixelBuffer(1024 * 1024 * 4))
                {
                    var sw = Stopwatch.StartNew();
                    AppearanceCodec.ReadPng(file, pixels, out w, out h);
                    read.Add(sw.Elapsed.TotalMilliseconds);
                    sw.Reset(); sw.Start();
                    var bytes = AppearanceCodec.WebP(pixels, w, h);
                    write.Add(sw.Elapsed.TotalMilliseconds);
                    total += bytes.Length;
                    sw.Reset(); sw.Start();
                    using (var decoded = AppearanceCodec.Pixels(bytes, w, h))
                    {
                        decode.Add(sw.Elapsed.TotalMilliseconds);
                        CheckAlpha(pixels, decoded, w, h);
                        AssetDiskCache.WriteTextureFile(path, AssetHash.Compute(bytes), new CachedTexture {
                            Width = w, Height = h, MipCount = 1, NativePixels = decoded, Format = (int)TextureFormat.RGBA32 });
                    }
                    AssetDiskCache.CompressTextureCache(path);
                    disk += new FileInfo(path).Length;
                    sw.Reset(); sw.Start();
                    using (var cached = AssetDiskCache.ReadTextureFile(path, null, true))
                    {
                        if (cached == null || cached.Width != w) throw new Exception("bad DHCF");
                        hot.Add(sw.Elapsed.TotalMilliseconds);
                    }
                    try { AppearanceCodec.Pixels(new byte[4], w, h).Dispose(); throw new Exception("bad WebP accepted"); }
                    catch (FormatException) { }
                }
                if (NativePixelBuffer.AllocatedBytes != 0) throw new Exception("native leak");
            }
            try
            {
                using (var cancelled = AssetDiskCache.ReadTextureFile(path, null, true, () => true))
                    throw new Exception("cancel ignored");
            }
            catch (OperationCanceledException) { }
            if (NativePixelBuffer.AllocatedBytes != 0) throw new Exception("cancel leak");
            foreach (string file in Directory.GetFiles(root, "*.obj", SearchOption.AllDirectories))
            {
                byte[] input = File.ReadAllBytes(file);
                if (input.Length == 0) continue;
                var sw = Stopwatch.StartNew();
                var result = AppearanceCodec.Compress(input);
                pack.Add(sw.Elapsed.TotalMilliseconds);
                sw.Reset(); sw.Start();
                var raw = AppearanceCodec.Decompress(result, input.Length);
                unpack.Add(sw.Elapsed.TotalMilliseconds);
                if (Convert.ToBase64String(AssetHash.Compute(input)) != Convert.ToBase64String(AssetHash.Compute(raw)))
                    throw new Exception("Zstd roundtrip");
            }
            Report("PNG + WIC scale", read);
            Report("WebP Q95", write);
            Report("WebP decode", decode);
            Report("DHCF read", hot);
            Report("Zstd OBJ encode", pack);
            Report("Zstd OBJ decode", unpack);
            Console.WriteLine("webpBytes=" + total + " dhcfBytes=" + disk + " livePixels=" +
                NativePixelBuffer.AllocatedBytes + ProcessMemory.Read() + " peakWorkingSet=" + ProcessMemory.Peak());
        }
    }
}
