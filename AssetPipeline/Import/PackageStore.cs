using System;
using System.IO;

namespace OC2DIYChef
{
    internal static class PackageStore
    {
        internal static bool Enabled;
        internal static string Root { get { return AssetDiskCache.Root; } }

        internal static string FileKey(string hash)
        {
            byte[] digest = Convert.FromBase64String(hash);
            if (digest.Length != 32) throw new FormatException("Invalid package key");
            return BitConverter.ToString(digest).Replace("-", "");
        }

        internal static string PathFor(string hash, bool online)
        {
            return Path.Combine(Path.Combine(Root, online ? "online" : "packages"), FileKey(hash) + ".pkg");
        }

        internal static void Write(string path, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temp, bytes);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal static byte[] Read(string path, string hash)
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length < 1 || info.Length > AppearancePackage.MaxSize) return null;
            var bytes = File.ReadAllBytes(path);
            return AppearancePackage.Digest(bytes) == hash ? bytes : null;
        }

        // A foreground import must never queue behind an encoder, including the
        // one preparing a confirmed appearance for a room.
        internal static RawResources TryPrepared(AppearanceSource source, Func<bool> cancelled)
        {
            if (!System.Threading.Monitor.TryEnter(source)) return null;
            try { return LoadCore(source, cancelled, false); }
            catch (AppearanceLimitException error)
            {
                ReportLimit(source, error);
                return null;
            }
            finally { System.Threading.Monitor.Exit(source); }
        }

        // A source key is local. Only the digest of a complete validated package
        // may be advertised to other members.
        internal static RawResources Load(AppearanceSource source, Func<bool> cancelled, bool validateOnly = false)
        {
            try { lock (source) return LoadCore(source, cancelled, true, validateOnly); }
            catch (AppearanceLimitException error)
            {
                ReportLimit(source, error);
                throw;
            }
        }

        static void ReportLimit(AppearanceSource source, AppearanceLimitException error)
        {
            AppearanceNotice.Report(source, error.Transfer ? AppearanceNotice.Reason.Transfer : AppearanceNotice.Reason.Decoded);
        }

        static RawResources LoadCore(AppearanceSource source, Func<bool> cancelled, bool create, bool validateOnly = false)
        {
            string key = source.Hash ?? source.Compute();
            source.Hash = key;
            // Rebuild pre-deduplication packages without changing the source identity used by peers.
            string pointer = Path.Combine(Path.Combine(Root, "catalog"), FileKey(key) + ".protocol-v2.ref");
            byte[] bytes = null;
            string hash = source.PackageHash;
            try
            {
                if (hash == null && File.Exists(pointer) && new FileInfo(pointer).Length == 32)
                    hash = Convert.ToBase64String(File.ReadAllBytes(pointer));
                if (hash != null) bytes = Read(PathFor(hash, false), hash);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            bool created = bytes == null;
            if (created)
            {
                if (!create) return null;
                bytes = AppearancePackage.Encode(source, cancelled);
                hash = AppearancePackage.Digest(bytes);
            }
            string body;
            byte[] v1Package = null;
            Action<byte[]> collect = source.PackageHash == null || created ? new Action<byte[]>(data => v1Package = data) : null;
            var result = AppearancePackage.Decode(bytes, hash, key, source.Hat, source.Allows, cancelled, out body, validateOnly, collect);
            try
            {
                if (body != (source.Body ?? "")) throw new FormatException("Package template mismatch");
                if (created)
                {
                    try
                    {
                        Write(PathFor(hash, false), bytes);
                        Write(pointer, Convert.FromBase64String(hash));
                    }
                    catch (IOException) { return result; }
                    catch (UnauthorizedAccessException) { return result; }
                }
                if (collect != null)
                {
                    string compatible = v1Package == null ? null : v1Package == bytes ? hash : AppearancePackage.Digest(v1Package);
                    if (v1Package != null && v1Package != bytes)
                    {
                        string path = PathFor(compatible, false);
                        try { if (Read(path, compatible) == null) Write(path, v1Package); }
                        catch (IOException) { compatible = null; }
                        catch (UnauthorizedAccessException) { compatible = null; }
                    }
                    source.ProtocolV1PackageHash = compatible;
                }
                source.PackageHash = hash;
                return result;
            }
            catch { result.Dispose(); throw; }
        }
    }
}
