using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OC2DIYChef
{
    // All Unity objects created by an import belong here. Borrowed game assets never do.
    internal sealed class ResourceCache
    {
        internal static readonly List<ResourceCache> All = new List<ResourceCache>();
        internal static ImportWorker Worker;
        internal readonly string Name, Path;
        internal readonly bool IsHat;
        internal AppearanceSource Source;
        internal Func<Func<bool>, RawResources> ReadRemote;
        internal string PackageHash;
        internal DIYChefAvatarData Chef;
        internal HatData Hat;
        internal int References;
        // ResourceUse records real use. Speculative builds stay first in eviction order.
        internal float LastUsed = -1;
        internal long Bytes;
        internal bool Imported;
        internal bool OriginalFirst;
        internal readonly HashSet<ChefMeshReplacer.ChefModelType> FailedModels = new HashSet<ChefMeshReplacer.ChefModelType>();
        internal bool ImportFailed;
        internal readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        internal readonly Dictionary<string, ObjImporter.MeshData> Geometry = new Dictionary<string, ObjImporter.MeshData>();
        internal readonly List<MeshBinding> Bindings = new List<MeshBinding>();
        internal readonly Dictionary<string, Dictionary<string, float>> Materials = new Dictionary<string, Dictionary<string, float>>();
        readonly List<Object> owned = new List<Object>();

        internal ResourceCache(string name, string path, bool hat)
        {
            Name = name; Path = path; IsHat = hat;
            All.Add(this);
        }

        internal T Own<T>(T value, long bytes) where T : Object
        {
            owned.Add(value);
            Bytes += bytes;
            return value;
        }

        internal bool Ready(ChefMeshReplacer.ChefModelType type)
        {
            return IsHat ? Hat.prefab != null : Chef.GetPrefab(type) != null;
        }

        internal bool Failed(ChefMeshReplacer.ChefModelType type)
        {
            return ImportFailed || FailedModels.Contains(type);
        }

        static long TextureBytes(Texture2D texture)
        {
            var format = texture.format;
            int w = texture.width, h = texture.height;
            if (format == TextureFormat.DXT1 || format == TextureFormat.DXT5)
            {
                int levels;
                return AppearanceTexture.Layout(w, h, format == TextureFormat.DXT1 ? 8 : 16, out levels);
            }
            long size = 0;
            int count = texture.mipmapCount;
            for (int i = 0; i < count; i++)
            {
                size += (long)w * h * (format == TextureFormat.RGB24 ? 3 : 4);
                w = Math.Max(1, w/2);
                h = Math.Max(1, h/2);
            }
            return size;
        }

        static Texture2D Upload(CachedTexture cached, bool fullMipChain)
        {
            var texture = new Texture2D(cached.Width, cached.Height, (TextureFormat)cached.Format,
                fullMipChain || cached.MipCount > 1);
            try
            {
                if (cached.NativePixels != null)
                    texture.LoadRawTextureData(cached.NativePixels.Pointer, cached.NativePixels.Length);
                else texture.LoadRawTextureData(cached.Pixels);
                texture.Apply(fullMipChain && cached.Format == (int)TextureFormat.RGBA32, true);
                return texture;
            }
            catch { Object.Destroy(texture); throw; }
        }

        void UploadTexture(string key, RawTexture input, bool writeOriginal)
        {
            var upload = Stopwatch.StartNew();
            Texture2D texture;
            if (input.Cached != null)
            {
                using (var cached = input.Cached)
                    texture = Own(Upload(cached, input.FromPackage || input.DecodedPng), 0);
            }
            else
            {
                texture = Own(new Texture2D(2, 2, TextureFormat.RGBA32, true), 0);
                if (!texture.LoadImage(input.PNG, !writeOriginal))
                    throw new FormatException("PNG decode: " + key);
                if (writeOriginal)
                {
                    var cached = new CachedTexture { Width = texture.width, Height = texture.height,
                        Format = (int)texture.format, MipCount = texture.mipmapCount,
                        Pixels = texture.GetRawTextureData() };
                    texture.Apply(false, true);
                    AssetDiskCache.QueueTextureWrite(input.Source, input.Fingerprint, cached);
                }
            }
            Bytes += TextureBytes(texture);
            Textures.Add(key, texture);
            DIYChefPlugin.Log("Texture " + Name + "/" + key + " source=" +
                (input.FromPackage ? "package" : input.DecodedPng ? "worker-png" : input.Cached != null ? input.Cached.Compressed ? "disk-lz4" : "disk-pixels" : "png") +
                " format=" + texture.format + " size=" + texture.width + "x" + texture.height +
                " decodeUploadMs=" + upload.Elapsed.TotalMilliseconds.ToString("F2"));
        }

        void CheckUiBudget(Dictionary<string, ObjImporter.MeshData> meshes, long additional)
        {
            long projected = additional + 4096;
            foreach (var resource in All) projected += resource.Bytes;
            foreach (var part in meshes)
            {
                if (part.Key == "Knife") continue;
                projected += 512;
                if (MeshBinding.Find(this, part.Value, part.Key == "Body_Body", DIYChefAvatarData.BindingNames(part.Key)) == null)
                    projected += MeshBinding.EstimatedBytes(part.Value);
            }
            if (projected > ChefUiCache.Budget)
                throw new OperationCanceledException("UI cache budget reached");
        }

        internal IEnumerator Prepare(ChefMeshReplacer.ChefModelType type, bool preparedOnly = false)
        {
            int checkpoint = owned.Count;
            int bindingCheckpoint = Bindings.Count;
            long previousBytes = Bytes;
            bool completed = false;
            var clock = Stopwatch.StartNew();
            try
            {
                if (preparedOnly && Imported) CheckUiBudget(Geometry, 0);
                if (!Imported)
                {
                    while (Worker != null && !Worker.Completed) yield return null;
                    Worker = new ImportWorker(Path, IsHat, DIYChefAvatarData.AllowsPart);
                    var worker = Worker;
                    worker.PrepareMesh = MeshCompaction.Compact;
                    var source = Source;
                    if (ReadRemote != null) worker.ReadPackage = ReadRemote;
                    else if (preparedOnly)
                        worker.ReadPackage = cancelled => PackageStore.TryPrepared(source, cancelled)
                            ?? throw new OperationCanceledException("UI package unavailable");
                    else if (PackageStore.Enabled && source != null)
                    {
                        worker.ReadPackage = cancelled => PackageStore.TryPrepared(source, cancelled);
                        worker.DecodePng = AppearanceTexture.ReadOriginal;
                    }
                    worker.Start(preparedOnly);
                    try
                    {
                        // Read completion first so the last queued texture is never missed.
                        while (true)
                        {
                            bool done = worker.Completed;
                            KeyValuePair<string, RawTexture> item;
                            if (worker.TryTakeUpload(out item)) UploadTexture(item.Key, item.Value, false);
                            else if (done) break;
                            yield return null;
                        }
                        if (worker.Error != null) throw new FormatException(worker.Stage, worker.Error);
                        DIYChefPlugin.Log("Import " + Name + " readParseMs=" + worker.ReadParseMs.ToString("F2") +
                            " sourceVertices=" + worker.SourceVertices + " runtimeVertices=" + worker.RuntimeVertices +
                            " temporaryBytes=" + worker.Data.Bytes + " meshDiskHits=" + worker.MeshCacheHits +
                            " textureDiskHits=" + worker.TextureCacheHits +
                            " textureReadMs=" + worker.TextureReadMs.ToString("F2") +
                            " meshReadMs=" + worker.MeshReadMs.ToString("F2") +
                            " materialReadMs=" + worker.MaterialReadMs.ToString("F2") +
                            " meshSourceReadHashMs=" + worker.Timings.SourceHashMs.ToString("F2") +
                            " cacheReadMs=" + worker.Timings.CacheReadMs.ToString("F2") +
                            " payloadHashMs=" + worker.Timings.PayloadHashMs.ToString("F2") +
                            " textureDecodeMs=" + worker.Timings.TextureDecodeMs.ToString("F2") +
                            " meshDecodeMs=" + worker.Timings.MeshDecodeMs.ToString("F2") +
                            " workerCpuMs=" + worker.CpuMs.ToString("F2") + " collections=" + worker.Collections +
                            " files=" + worker.Files +
                            " hashContexts=" + worker.HashTimings.Contexts + " hashContextReleases=" + worker.HashTimings.Releases +
                            " nativeHashes=" + worker.HashTimings.Hashes +
                            " hashAcquireMs=" + worker.HashTimings.AcquireMs.ToString("F2") +
                            " hashCreateMs=" + worker.HashTimings.CreateMs.ToString("F2") +
                            " hashFinishMs=" + worker.HashTimings.FinishMs.ToString("F2") +
                            " hashDestroyMs=" + worker.HashTimings.DestroyMs.ToString("F2") +
                            " hashReleaseMs=" + worker.HashTimings.ReleaseMs.ToString("F2") +
                            " nativePixelBytes=" + NativePixelBuffer.AllocatedBytes);
                        var raw = worker.Data;
                        if (preparedOnly) CheckUiBudget(raw.Meshes, raw.Bytes);
                        bool writeOriginal = AssetDiskCache.Enabled && !worker.OriginalFirst;
                        // Clear each byte/array buffer as it is consumed, before the next upload.
                        foreach (string key in new List<string>(raw.Textures.Keys))
                        {
                            var input = raw.Textures[key];
                            // Only one decoded texture write can retain a pixel buffer at a time.
                            while (input.Cached == null && writeOriginal && AssetDiskCache.WriterBusy)
                                yield return null;
                            UploadTexture(key, input, writeOriginal);
                            raw.Textures.Remove(key);
                            yield return null;
                        }
                        foreach (var alias in raw.TextureAliases)
                            Textures.Add(alias.Key, Textures[alias.Value]);
                        foreach (string key in new List<string>(raw.Meshes.Keys))
                        {
                            var data = raw.Meshes[key];
                            // Keep immutable geometry, rather than an uploaded Unity mesh to clone.
                            Geometry.Add(key, data);
                            Bytes += data.EstimatedBytes;
                            raw.Meshes.Remove(key);
                            yield return null;
                        }
                        foreach (var pair in raw.Materials) Materials.Add(pair.Key, pair.Value);
                        Imported = true;
                        OriginalFirst = worker.OriginalFirst;
                    }
                    finally
                    {
                        worker.Cancel();
                    }
                }
                if (!Ready(type))
                {
                    var build = IsHat ? Hat.Build() : Chef.CreatePrefabModel(type);
                    try { while (build.MoveNext()) yield return null; }
                    finally { var disposable = build as IDisposable; if (disposable != null) disposable.Dispose(); }
                }
                completed = true;
                if (OriginalFirst) TextureUpgrade.Enqueue(this);
                DIYChefPlugin.Log("Ready " + Name + "/" + type + " prepareMs=" +
                    clock.Elapsed.TotalMilliseconds.ToString("F2") + " cacheBytes=" + Bytes);
            }
            finally
            {
                if (!completed)
                {
                    // A failed/cancelled variant must not destroy an already published variant.
                    Bindings.RemoveRange(bindingCheckpoint, Bindings.Count - bindingCheckpoint);
                    for (int i = owned.Count - 1; i >= checkpoint; i--)
                    {
                        if (owned[i] != null) Object.Destroy(owned[i]);
                        owned.RemoveAt(i);
                    }
                    Bytes = previousBytes;
                    if (!Imported || checkpoint == 0)
                    {
                        Textures.Clear(); Geometry.Clear(); Materials.Clear(); Imported = false;
                    }
                }
            }
        }

        internal void ReplaceOriginal(string key, CachedTexture cached)
        {
            Texture2D previous;
            if (!Textures.TryGetValue(key, out previous) || previous == null) return;
            var texture = Upload(cached, true);
            try
            {
                foreach (var item in owned)
                    ResourceUse.ReplaceDiffuse(item as Material, previous, texture);
                ResourceUse.ReplaceLiveDiffuse(previous, texture);
            }
            catch
            {
                foreach (var item in owned)
                    ResourceUse.ReplaceDiffuse(item as Material, texture, previous);
                ResourceUse.ReplaceLiveDiffuse(texture, previous);
                Object.Destroy(texture);
                throw;
            }
            // First display and package import may choose different owners for the same PNG.
            foreach (string name in new List<string>(Textures.Keys))
                if (Textures[name] == previous) Textures[name] = texture;
            Bytes += TextureBytes(texture) - TextureBytes(previous);
            owned.Remove(previous);
            owned.Add(texture);
            Object.Destroy(previous);
        }

        internal void Evict()
        {
            LastUsed = -1;
            OriginalFirst = false;
            TextureUpgrade.Forget(this);
            if (Chef != null) Chef.ClearPrefabs();
            if (Hat != null && Bytes != 0) Hat.prefab = null;
            for (int i = owned.Count - 1; i >= 0; i--)
                if (owned[i] != null) Object.Destroy(owned[i]);
            owned.Clear(); Bindings.Clear(); Textures.Clear(); Geometry.Clear(); Materials.Clear();
            Bytes = 0; Imported = false;
        }

        internal static bool OwnsMaterial(Material material)
        {
            foreach (var entry in All)
                if (entry.owned.Contains(material)) return true;
            return false;
        }
    }
}
