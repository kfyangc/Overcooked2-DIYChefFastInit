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

        static void CheckFallback()
        {
            var data = new ObjImporter.MeshData {
                Vertices = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0),
                    new Vector3(0, 0.000001f, 0), new Vector3(0, 1, 0) },
                Normals = new Vector3[4], UV = new Vector2[4], Triangles = new[] { 0, 1, 2 }
            };
            using (var stream = new MemoryStream())
            {
                var writer = new BinaryWriter(stream);
                if (AppearanceMesh.Write(writer, data)) throw new Exception("degenerate quantization accepted");
                stream.Position = 0;
                int budget = 4096;
                var decoded = AppearanceMesh.Read(new BinaryReader(stream), ref budget);
                if (decoded.Vertices[2].y != data.Vertices[2].y) throw new Exception("lossy fallback");
                data.Triangles[2] = 3;
                if (!AppearanceMesh.Write(writer, data)) throw new Exception("safe mesh rejected");
                data.Triangles[1] = -1;
                try { AppearanceMesh.Write(writer, data); throw new Exception("negative index accepted"); }
                catch (FormatException) { }
                data.Vertices[1].y = float.NaN;
                try { AppearanceMesh.Write(writer, data); throw new Exception("NaN accepted"); }
                catch (FormatException) { }
            }
        }

        static void Foreground(AppearanceSource source, bool original)
        {
            var worker = new ImportWorker(source.DirectoryPath, source.Hat != null, source.Allows);
            worker.ReadPackage = cancel => PackageStore.TryPrepared(source, cancel);
            worker.Start();
            try
            {
                var timer = Stopwatch.StartNew();
                while (!worker.Completed)
                {
                    if (timer.ElapsedMilliseconds > 10000) throw new Exception("foreground blocked behind encoder");
                    System.Threading.Thread.Sleep(1);
                }
                if (worker.Error != null) throw worker.Error;
                if (worker.OriginalFirst != original || worker.Data.Textures.Count == 0)
                    throw new Exception("wrong foreground path");
                foreach (var input in worker.Data.Textures.Values)
                    if (input.GenerateMips == original || !original && input.Cached.NativePixels == null)
                        throw new Exception("wrong foreground texture");
            }
            finally { worker.Cancel(); }
        }

        static void CheckUpgrade(AppearanceSource source)
        {
            var stale = new ResourceCache { Source = source };
            TextureUpgrade.Enqueue(stale);
            TextureUpgrade.Update(null);
            TextureUpgrade.Forget(stale);
            var current = new ResourceCache { Source = source };
            TextureUpgrade.Enqueue(current);
            TextureUpgrade.Enqueue(current);
            var timer = Stopwatch.StartNew();
            while (source.PackageHash == null || current.OriginalFirst)
            {
                if (timer.ElapsedMilliseconds > 10000) throw new Exception("texture upgrade timeout");
                int before = current.Uploaded;
                TextureUpgrade.Update(current);
                if (current.Uploaded != before) throw new Exception("upload during active construction");
                TextureUpgrade.Update(null);
                if (current.Uploaded > before + 1) throw new Exception("multiple uploads in one frame");
                System.Threading.Thread.Sleep(1);
            }
            TextureUpgrade.Shutdown();
            if (stale.Uploaded != 0 || current.Uploaded == 0 || NativePixelBuffer.AllocatedBytes != 0)
                throw new Exception("stale upload or pixel leak");
        }

        static void FirstDisplay(AppearanceSource source)
        {
            string old = AssetDiskCache.Root;
            string root = Path.Combine(old, "first-" + Guid.NewGuid().ToString("N"));
            try
            {
                AssetDiskCache.Root = root;
                Foreground(source, true);
                if (source.PackageHash != null) throw new Exception("foreground performed encoding");
                lock (source) Foreground(source, true);
                CheckUpgrade(source);
                Foreground(source, false);
                File.WriteAllBytes(PackageStore.PathFor(source.PackageHash, false), new byte[0]);
                Foreground(source, true);
                using (PackageStore.Load(source, null)) { }
                Foreground(source, false);
                Console.WriteLine("PASS original first, encoder busy, cancelled upgrade, frame budget, warm Q95, corrupt cache recovery");
            }
            finally
            {
                source.PackageHash = null;
                AssetDiskCache.Root = old;
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        static void Packages(string root, string output)
        {
            CheckFallback();
            PackageStore.Enabled = true;
            var files = new List<string>();
            var sizes = new List<int>();
            var encodes = new List<double>();
            var decodes = new List<double>();
            int hats = 0;
            foreach (string path in Directory.GetDirectories(root))
            {
                if (File.Exists(Path.Combine(path, "INFO"))) files.Add(path);
                if (Path.GetFileName(path) == "HATS") files.AddRange(Directory.GetDirectories(path));
            }
            files.Sort(StringComparer.Ordinal);
            var lines = new List<string>();
            foreach (string path in files)
            {
                string hat = File.Exists(Path.Combine(path, "INFO")) ? null : Path.GetFileName(path);
                if (hat != null) hats++;
                var source = new AppearanceSource(path, hat == null ? "Chef_Base" : null, hat, x => true);
                source.Hash = source.Compute();
                var watch = Stopwatch.StartNew();
                var bytes = AppearancePackage.Encode(source, null);
                encodes.Add(watch.Elapsed.TotalMilliseconds);
                sizes.Add(bytes.Length);
                string hash = AppearancePackage.Digest(bytes);
                lines.Add(hash);
                string body;
                watch.Reset(); watch.Start();
                using (var data = AppearancePackage.Decode(bytes, hash, source.Hash, hat, x => true, null, out body))
                {
                    decodes.Add(watch.Elapsed.TotalMilliseconds);
                    if (body != (source.Body ?? "") || data.Meshes.Count == 0) throw new Exception("package mismatch");
                }
                if (sizes.Count == 1)
                {
                    FirstDisplay(source);
                    RoomProbe.Run(bytes, hash, source.Hash);
                    using (PackageStore.Load(source, null)) { }
                    if (source.PackageHash != hash) throw new Exception("published package mismatch");
                    var local = PackageStore.PathFor(hash, false);
                    var stamp = File.GetLastWriteTimeUtc(local);
                    using (PackageStore.Load(source, null)) { }
                    if (stamp != File.GetLastWriteTimeUtc(local)) throw new Exception("hot load rewrote file");
                    File.WriteAllBytes(local, new byte[0]);
                    using (PackageStore.Load(source, null)) { }
                    if (PackageStore.Read(local, hash) == null) throw new Exception("package not repaired");
                    bytes[0] ^= 1;
                    try { AppearancePackage.Decode(bytes, hash, source.Hash, hat, x => true, null, out body).Dispose();
                        throw new Exception("hash accepted"); }
                    catch (FormatException) { }
                    try { AppearancePackage.Decode(bytes, AppearancePackage.Digest(bytes), source.Hash, hat, x => true, null, out body).Dispose();
                        throw new Exception("magic accepted"); }
                    catch (FormatException) { }
                    bytes[0] ^= 1;
                    try { AppearancePackage.Decode(bytes, hash, source.Hash, hat, x => true, () => true, out body).Dispose();
                        throw new Exception("cancel ignored"); }
                    catch (OperationCanceledException) { }
                }
                if (NativePixelBuffer.AllocatedBytes != 0) throw new Exception("native leak in package");
            }
            sizes.Sort();
            Report("package encode", encodes);
            Report("package decode", decodes);
            Console.WriteLine("packages=" + sizes.Count + " hats=" + hats + " medianBytes=" + sizes[sizes.Count/2] +
                " maxBytes=" + sizes[sizes.Count-1] + " peakWorkingSet=" + ProcessMemory.Peak());
            Console.WriteLine("digest=" + AppearancePackage.Digest(System.Text.Encoding.UTF8.GetBytes(string.Join("", lines.ToArray()))));
        }

        public static void Run()
        {
            string root = Environment.GetEnvironmentVariable("CHEF_SAMPLES");
            string output = Path.GetFullPath("artifacts/codec-probe");
            Directory.CreateDirectory(output);
            AssetHash.Warning = AssetDiskCache.Log = Console.WriteLine;
            AssetDiskCache.Root = output;
            AppearanceCodec.Initialise(output);
            if (Environment.GetEnvironmentVariable("CHEF_PACKAGES") == "1") { Packages(root, output); return; }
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
