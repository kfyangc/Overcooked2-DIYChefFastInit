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

        static unsafe void CheckOriginal(RawTexture input)
        {
            if (!input.DecodedPng || input.Cached == null || input.PNG != null)
                throw new Exception("local PNG was not decoded on the worker");
            var cached = input.Cached;
            int w, h;
            using (var source = new NativePixelBuffer(cached.Width * cached.Height * 4))
            {
                AppearanceCodec.ReadPng(input.Source, source, out w, out h);
                if (w != cached.Width || h != cached.Height) throw new Exception("PNG dimensions");
                var src = (uint*)source.Pointer;
                var dst = (uint*)cached.NativePixels.Pointer;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (src[y*w+x] != dst[(h-y-1)*w+x]) throw new Exception("PNG pixel or row mismatch");
            }
        }

        static void Foreground(AppearanceSource source, bool original)
        {
            var worker = new ImportWorker(source.DirectoryPath, source.Hat != null, source.Allows);
            worker.ReadPackage = cancel => PackageStore.TryPrepared(source, cancel);
            worker.DecodePng = AppearanceTexture.ReadOriginal;
            worker.PrepareMesh = MeshCompaction.Compact;
            worker.Start();
            try
            {
                var timer = Stopwatch.StartNew();
                int uploads = 0;
                while (true)
                {
                    if (timer.ElapsedMilliseconds > 10000) throw new Exception("foreground blocked behind encoder");
                    bool done = worker.Completed;
                    KeyValuePair<string, RawTexture> item;
                    if (worker.TryTakeUpload(out item))
                    {
                        using (item.Value.Cached) CheckOriginal(item.Value);
                        uploads++;
                    }
                    else if (done) break;
                    else System.Threading.Thread.Sleep(1);
                }
                if (worker.Error != null) throw worker.Error;
                if (worker.OriginalFirst != original || uploads + worker.Data.Textures.Count == 0)
                    throw new Exception("wrong foreground path");
                foreach (var input in worker.Data.Textures.Values)
                {
                    if (input.FromPackage == original || !original && input.Cached.NativePixels == null)
                        throw new Exception("wrong foreground texture");
                    if (original && input.PNG != null)
                        using (var supported = AppearanceTexture.ReadOriginal(input.Source, () => false))
                            if (supported != null) throw new Exception("supported PNG fell back to Unity");
                }
                if (original) Console.WriteLine("Foreground worker uploads=" + uploads + " remaining=" + worker.Data.Textures.Count);
            }
            finally { worker.Cancel(); }
        }

        static void CheckPngBudget()
        {
            const int mib = 1024 * 1024;
            using (var other = new NativePixelBuffer(16 * mib))
            using (var first = AppearanceCodec.AllocatePixels(2048, 2048, true, () => false))
            using (var second = AppearanceCodec.AllocatePixels(2048, 2048, true, () => false))
            {
                if (first.Length != 22369620 || NativePixelBuffer.AllocatedBytes != 16 * mib + first.Length * 2)
                    throw new Exception("unexpected PNG mip allocation");
                using (var waiting = new System.Threading.ManualResetEvent(false))
                {
                    Exception error = null;
                    var thread = new System.Threading.Thread(() =>
                    {
                        try
                        {
                            using (AppearanceCodec.AllocatePixels(2048, 2048, true, () => { waiting.Set(); return false; })) { }
                        }
                        catch (Exception ex) { error = ex; }
                    }) { IsBackground = true };
                    thread.Start();
                    if (!waiting.WaitOne(2000, false) || thread.Join(50)) throw new Exception("third PNG did not wait");
                    first.Dispose();
                    if (!thread.Join(2000) || error != null) throw new Exception("PNG did not resume on release", error);
                }
                using (var blocked = new NativePixelBuffer(16 * mib))
                {
                    int checks = 0;
                    try
                    {
                        using (AppearanceCodec.AllocatePixels(2048, 2048, true, () => ++checks > 1)) { }
                        throw new Exception("blocked PNG ignored cancellation");
                    }
                    catch (OperationCanceledException) { }
                }
            }
            if (NativePixelBuffer.AllocatedBytes != 0) throw new Exception("PNG buffer leak");
            Console.WriteLine("PASS exact mip allocation, wait, release and cancellation");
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
                using (var concurrent = new NativePixelBuffer(32 * 1024 * 1024))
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

        static unsafe byte[] TestWebP(int w, int h, bool alpha)
        {
            using (var pixels = new NativePixelBuffer(w*h*4))
            {
                var data = (byte*)pixels.Pointer;
                for (int i = 0; i < pixels.Length; i++)
                    data[i] = i % 4 == 3 ? (byte)255 : (byte)(i % 251);
                if (alpha) data[pixels.Length-1] = 254;
                return AppearanceCodec.WebP(pixels, w, h);
            }
        }

        static string CheckTexture(byte[] bytes, int w, int h, TextureFormat format, int length, int levels)
        {
            using (var texture = AppearanceTexture.Load(bytes, w, h, null))
            using (var hash = AssetHash.Create())
            {
                if (texture.Width != w || texture.Height != h || texture.Format != (int)format ||
                    texture.PixelLength != length || texture.MipCount != levels)
                    throw new Exception("bad layout for " + format);
                hash.Append(texture.NativePixels.Pointer, texture.PixelLength);
                return BitConverter.ToString(hash.Finish());
            }
        }

        static void CheckDxt(string output)
        {
            string root = Path.Combine(output, "dxt-" + Guid.NewGuid().ToString("N"));
            AssetDiskCache.Root = root;
            try
            {
                AppearanceTexture.Dxt1 = AppearanceTexture.Dxt5 = true;
                byte[] opaque = TestWebP(8, 4, false), alpha = TestWebP(4, 8, true);
                string expected = CheckTexture(opaque, 8, 4, TextureFormat.DXT1, 40, 4);
                string path = Directory.GetFiles(Path.Combine(root, "dxt"), "*.dxt")[0];
                byte[] large = TestWebP(256, 256, false);
                byte[] key = AssetHash.Compute(large);
                string largePath = Path.Combine(Path.Combine(root, "dxt"), BitConverter.ToString(key).Replace("-", "") + ".dxt");
                int levels;
                int length = AssetDiskCache.DxtLayout(256, 256, 8, out levels);
                string digest = CheckTexture(large, 256, 256, TextureFormat.DXT1, length, levels);
                string oldPath = Path.Combine(Directory.CreateDirectory(Path.Combine(root, "online")).FullName, Path.GetFileName(largePath));
                File.Move(largePath, oldPath);
                AssetDiskCache.MigrateDxtFiles();
                if (File.Exists(oldPath) || !File.Exists(largePath) || !AssetDiskCache.CompressTextureCache(largePath))
                    throw new Exception("DXT migration or compression");
                byte[] compressed = File.ReadAllBytes(largePath);
                if (compressed.Length >= length || BitConverter.ToInt32(compressed, 4) != 2)
                    throw new Exception("DXT compression");
                using (var hit = AssetDiskCache.ReadDxt(key, 256, 256, null))
                    if (hit == null || !hit.Compressed) throw new Exception("compressed DXT cache miss");
                if (CheckTexture(large, 256, 256, TextureFormat.DXT1, length, levels) != digest)
                    throw new Exception("DXT lossless round trip");
                compressed[compressed.Length - 1] ^= 1;
                File.WriteAllBytes(largePath, compressed);
                if (CheckTexture(large, 256, 256, TextureFormat.DXT1, length, levels) != digest ||
                    new FileInfo(largePath).Length != length + 88)
                    throw new Exception("compressed DXT repair");
                DateTime old = DateTime.UtcNow.AddDays(-1);
                File.SetLastWriteTimeUtc(path, old);
                if (expected != CheckTexture(opaque, 8, 4, TextureFormat.DXT1, 40, 4) ||
                    File.GetLastWriteTimeUtc(path) <= old.AddHours(1)) throw new Exception("DXT reuse");
                try { AppearanceTexture.Load(opaque, 8, 4, () => true).Dispose(); throw new Exception("cancel ignored"); }
                catch (OperationCanceledException) { }
                byte[] saved = File.ReadAllBytes(path);
                saved[saved.Length-1] ^= 1;
                File.WriteAllBytes(path, saved);
                if (CheckTexture(opaque, 8, 4, TextureFormat.DXT1, 40, 4) != expected ||
                    File.ReadAllBytes(path)[saved.Length-1] == saved[saved.Length-1]) throw new Exception("DXT repair");
                CheckTexture(alpha, 4, 8, TextureFormat.DXT5, 80, 4);
                CheckTexture(TestWebP(12, 4, true), 12, 4, TextureFormat.DXT5, 112, 4);
                AppearanceTexture.Dxt5 = false;
                CheckTexture(alpha, 4, 8, TextureFormat.RGBA32, 172, 1);
                AppearanceTexture.Dxt1 = false;
                CheckTexture(opaque, 8, 4, TextureFormat.RGBA32, 172, 1);
                CheckTexture(TestWebP(2048, 2048, false), 2048, 2048, TextureFormat.RGBA32, 22369620, 1);
                AppearanceTexture.Dxt1 = AppearanceTexture.Dxt5 = true;
                CheckTexture(TestWebP(7, 5, false), 7, 5, TextureFormat.RGBA32, 168, 1);
                int calls = 0;
                try { AppearanceTexture.Load(TestWebP(16, 4, true), 16, 4, () => ++calls == 3).Dispose();
                    throw new Exception("cold conversion ignored cancellation"); }
                catch (OperationCanceledException) { }
                if (NativePixelBuffer.AllocatedBytes != 0) throw new Exception("DXT leak");
                Console.WriteLine("PASS DXT1/5 full chains, RGBA fallback, repair, LRU touch and cancellation");
            }
            finally
            {
                AssetDiskCache.Root = output;
                // Windows can briefly defer removal of a replaced cache file.
                for (int i = 0; Directory.Exists(root); i++)
                {
                    try { Directory.Delete(root, true); }
                    catch (IOException) { if (i >= 5) throw; System.Threading.Thread.Sleep(50); }
                }
            }
        }

        // Use two individually valid parts whose combined geometry exceeds the v1 limit.
        static void CheckSharedBudget()
        {
            const int corners = 480000;
            var block = AppearanceCodec.Compress(new byte[64 + corners * 20]);
            var webp = TestWebP(8, 4, false);
            var source = new byte[32];
            byte[] bytes;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(0x50414344);
                writer.Write(AppearancePackage.PackageFormatV3);
                writer.Write(false);
                writer.Write(source);
                writer.Write("Chef_Base");
                writer.Write((byte)2);
                foreach (string name in new[] { "Head", "Eyes" })
                {
                    writer.Write(name);
                    writer.Write(corners);
                    writer.Write(corners);
                    writer.Write((byte)1);
                    writer.Write(block.Length);
                    writer.Write(block);
                }
                writer.Write((byte)1);
                writer.Write("Head");
                writer.Write((byte)0);
                writer.Write((byte)2);
                foreach (string name in new[] { "Head", "Eyes" })
                {
                    writer.Write(name);
                    writer.Write((ushort)8);
                    writer.Write((ushort)4);
                    writer.Write(name == "Head" ? webp.Length : -1);
                    if (name == "Head") writer.Write(webp);
                }
                bytes = stream.ToArray();
            }
            string body;
            bool advertised = false;
            using (var data = AppearancePackage.Decode(bytes, AppearancePackage.Digest(bytes),
                Convert.ToBase64String(source), null, x => true, null, out body, false, x => advertised = true))
            {
                if (advertised || data.Textures.Count != 1 || data.TextureAliases["t_Eyes"] != "t_Head")
                    throw new Exception("v1 geometry gate or v2 alias failed");
            }
            // Self references must fail, even when the digest matches the received bytes.
            bytes[bytes.Length - 4] = 254;
            try
            {
                AppearancePackage.Decode(bytes, AppearancePackage.Digest(bytes),
                    Convert.ToBase64String(source), null, x => true, null, out body, true).Dispose();
                throw new Exception("self reference accepted");
            }
            catch (FormatException) { }
            if (NativePixelBuffer.AllocatedBytes != 0) throw new Exception("shared budget leak");
            Console.WriteLine("PASS geometry over 32 MiB, v1 exclusion, shared texture and invalid reference");
        }

        static void CheckGeometry(RawResources raw, string name)
        {
            long before = 0, after = 0, vertices = 0, compact = 0, indices = 0;
            var timer = new Stopwatch();
            foreach (var part in raw.Meshes)
            {
                var data = part.Value;
                var p = (Vector3[])data.Vertices.Clone();
                var n = (Vector3[])data.Normals.Clone();
                var uv = (Vector2[])data.UV.Clone();
                var triangles = (int[])data.Triangles.Clone();
                timer.Start();
                MeshCompaction.Compact(data, null);
                timer.Stop();
                if (triangles.Length != data.Triangles.Length) throw new Exception("triangle count");
                for (int i = 0; i < triangles.Length; i++)
                {
                    int a = triangles[i], b = data.Triangles[i];
                    if (!p[a].Equals(data.Vertices[b]) || !n[a].Equals(data.Normals[b]) ||
                        !uv[a].Equals(data.UV[b])) throw new Exception("changed corner in " + name + "/" + part.Key);
                }
                vertices += p.Length;
                compact += data.Vertices.Length;
                indices += triangles.Length;
                before += p.LongLength * 32 + triangles.LongLength * 4;
                after += data.EstimatedBytes;
                if (part.Key == "Knife") continue;
                before += 2 * (p.LongLength * 80 + triangles.LongLength * 4);
                after += 2 * (data.Vertices.LongLength * 80 + triangles.LongLength * 4);
            }
            Console.WriteLine("Runtime mesh " + name + " vertices=" + vertices + " unique=" + compact +
                " triangles=" + indices/3 + " uiGeometryBefore=" + before + " after=" + after +
                " workerMs=" + timer.Elapsed.TotalMilliseconds.ToString("F2"));
        }

        static void Packages(string root, string output)
        {
            int budget = AppearanceLimitException.DecodedLimit;
            AppearanceLimitException.Charge(ref budget, 80 * 1024 * 1024);
            AppearanceLimitException.Charge(ref budget, 48 * 1024 * 1024);
            if (budget != 0) throw new Exception("128 MiB boundary");
            try { AppearanceLimitException.Charge(ref budget, 1); throw new Exception("over budget accepted"); }
            catch (AppearanceLimitException e) { if (e.Transfer) throw; }
            AppearanceLimitException.CheckTransfer(8 * 1024 * 1024);
            try { AppearanceLimitException.CheckTransfer(8 * 1024 * 1024 + 1); throw new Exception("oversize accepted"); }
            catch (AppearanceLimitException e) { if (!e.Transfer) throw; }
            CheckFallback();
            CheckPngBudget();
            CheckDxt(output);
            CheckSharedBudget();
            PackageStore.Enabled = true;
            var files = new List<string>();
            var sizes = new List<int>();
            var encodes = new List<double>();
            var decodes = new List<double>();
            var warm = new List<double>();
            int dxt1 = 0, dxt5 = 0, rgba = 0;
            long resident = 0;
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
                    CheckGeometry(data, Path.GetFileName(path));
                    foreach (var input in data.Textures.Values)
                    {
                        resident += input.Cached.PixelLength;
                        if (input.Cached.Format == (int)TextureFormat.DXT1) dxt1++;
                        else if (input.Cached.Format == (int)TextureFormat.DXT5) dxt5++;
                        else rgba++;
                    }
                }
                watch.Reset(); watch.Start();
                using (AppearancePackage.Decode(bytes, hash, source.Hash, hat, x => true, null, out body))
                    warm.Add(watch.Elapsed.TotalMilliseconds);
                if (sizes.Count == 1)
                {
                    byte format = bytes[4];
                    bytes[4] = 1;
                    try { AppearancePackage.Decode(bytes, AppearancePackage.Digest(bytes), source.Hash, hat, x => true, null, out body).Dispose();
                        throw new Exception("old package accepted"); }
                    catch (FormatException) { }
                    bytes[4] = format;
                    FirstDisplay(source);
                    RoomProbe.Run(bytes, hash, source.Hash);
                    using (PackageStore.Load(source, null)) { }
                    if (source.PackageHash != hash) throw new Exception("published package mismatch");
                    RoomProbe.CheckProtocols(source);
                    if (format == AppearancePackage.PackageFormatV3 && source.ProtocolV1PackageHash != null)
                    {
                        string v1 = source.ProtocolV1PackageHash;
                        var expanded = PackageStore.Read(PackageStore.PathFor(v1, false), v1);
                        if (expanded[4] != 2 || expanded.Length <= bytes.Length) throw new Exception("v1 expansion");
                        using (var decoded = AppearancePackage.Decode(expanded, v1, source.Hash, hat, x => true, null, out body))
                            if (decoded.TextureAliases.Count == 0) throw new Exception("v1 duplicate not reused");
                        Console.WriteLine("PASS v1 bytes=" + expanded.Length + " v2 bytes=" + bytes.Length);
                        RoomProbe.Run(expanded, v1, source.Hash, 1);
                    }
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
            Report("warm package decode", warm);
            Console.WriteLine("DXT1=" + dxt1 + " DXT5=" + dxt5 + " RGBA32=" + rgba + " textureBytes=" + resident);
            Console.WriteLine("packages=" + sizes.Count + " hats=" + hats + " medianBytes=" + sizes[sizes.Count/2] +
                " maxBytes=" + sizes[sizes.Count-1] + " peakWorkingSet=" + ProcessMemory.Peak());
            Console.WriteLine("digest=" + AppearancePackage.Digest(System.Text.Encoding.UTF8.GetBytes(string.Join("", lines.ToArray()))));
        }

        public static void Run()
        {
            try { RunProbe(); }
            catch (Exception ex)
            {
                // The embedded runtime can fail while formatting an exception's stack trace.
                Console.Error.WriteLine(ex.GetType().Name + " " + ex.Message);
                throw;
            }
        }

        static void RunProbe()
        {
            string root = Environment.GetEnvironmentVariable("CHEF_SAMPLES");
            string output = Path.GetFullPath("artifacts/codec-probe");
            Directory.CreateDirectory(output);
            AssetHash.Warning = AssetDiskCache.Log = Console.WriteLine;
            AssetDiskCache.Root = output;
            AppearanceCodec.Initialise(output);
            if (!Lz4Codec.Initialise(output, Console.WriteLine)) throw new Exception("LZ4 unavailable");
            AssetDiskCache.BackgroundCompressionEnabled = false;
            if (Environment.GetEnvironmentVariable("CHEF_PACKAGES") == "1") { Packages(root, output); return; }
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
                using (var pixels = new NativePixelBuffer(AppearanceCodec.MaxEdge * AppearanceCodec.MaxEdge * 4))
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
