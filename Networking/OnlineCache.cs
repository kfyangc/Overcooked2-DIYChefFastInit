using System;
using System.Collections.Generic;
using System.IO;

namespace OC2DIYChef
{
    internal sealed class OnlineCache
    {
        readonly string directory;
        readonly string textureDirectory;
        readonly long limit;
        readonly HashSet<string> pinned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly object gate = new object();

        const long DefaultLimit = 2L * 1024 * 1024 * 1024;

        internal OnlineCache(string root, long limit = DefaultLimit)
        {
            directory = Path.Combine(root, "online");
            textureDirectory = Path.Combine(root, "dxt");
            this.limit = limit;
        }

        internal void Pin(IEnumerable<string> hashes)
        {
            lock (pinned)
            {
                pinned.Clear();
                foreach (string hash in hashes) pinned.Add(PackageStore.FileKey(hash) + ".pkg");
            }
        }

        internal byte[] Read(string hash)
        {
            string path = Path.Combine(directory, PackageStore.FileKey(hash) + ".pkg");
            lock (gate)
            {
                var bytes = PackageStore.Read(path, hash);
                if (bytes != null)
                {
                    try { File.SetLastWriteTimeUtc(path, DateTime.UtcNow); }
                    catch (IOException) { }
                }
                return bytes;
            }
        }

        internal bool Store(string hash, byte[] verified)
        {
            if (verified.Length == 0 || verified.Length > limit || verified.Length > AppearancePackage.MaxSize ||
                AppearancePackage.Digest(verified) != hash) return false;
            lock (gate)
            {
                string name = PackageStore.FileKey(hash) + ".pkg";
                if (!Reserve(name, verified.Length, false)) return false;
                PackageStore.Write(Path.Combine(directory, name), verified);
                return true;
            }
        }

        // A derived texture may replace other textures, never a transferable package.
        internal void StoreTexture(string key, int length, Action<string> write)
        {
            string name = PackageStore.FileKey(key) + ".dxt";
            lock (gate)
                if (Reserve(name, length, true)) write(Path.Combine(textureDirectory, name));
        }

        bool Reserve(string name, int length, bool texture)
        {
            if (length <= 0 || length > limit) return false;
            Directory.CreateDirectory(texture ? textureDirectory : directory);
            long total = length;
            var files = new List<FileInfo>();
            foreach (string folder in new[] { directory, textureDirectory })
            {
                if (!Directory.Exists(folder)) continue;
                foreach (var file in new DirectoryInfo(folder).GetFiles())
                {
                    if (file.Name.Length != 68 || file.Name == name) continue;
                    bool derived = file.Extension == ".dxt";
                    if (!derived && (folder != directory || file.Extension != ".pkg")) continue;
                    total += file.Length;
                    if (derived || !texture) files.Add(file);
                }
            }
            if (total <= limit) return true;
            files.Sort((a,b) => a.Extension == b.Extension
                ? a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc) : a.Extension == ".dxt" ? -1 : 1);
            foreach (var file in files)
            {
                if (total <= limit) break;
                lock (pinned)
                {
                    if (pinned.Contains(file.Name)) continue;
                    long size = file.Length;
                    file.Delete();
                    total -= size;
                }
            }
            return total <= limit;
        }
    }
}
