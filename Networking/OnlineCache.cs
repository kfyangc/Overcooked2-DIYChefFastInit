using System;
using System.Collections.Generic;
using System.IO;

namespace OC2DIYChef
{
    internal sealed class OnlineCache
    {
        readonly string directory;
        readonly long limit;
        readonly HashSet<string> pinned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly object gate = new object();

        internal OnlineCache(string root, long limit = 2L * 1024 * 1024 * 1024)
        {
            directory = Path.Combine(root, "online");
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
                var folder = Directory.CreateDirectory(directory);
                string name = PackageStore.FileKey(hash) + ".pkg";
                string path = Path.Combine(directory, name);
                long total = verified.Length;
                var files = new List<FileInfo>();
                foreach (var file in folder.GetFiles("*.pkg"))
                {
                    if (file.Name.Length != 68 || file.Name == name) continue;
                    files.Add(file);
                    total += file.Length;
                }
                files.Sort((a,b) => a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc));
                foreach (var file in files)
                {
                    if (total <= limit) break;
                    lock (pinned)
                    {
                        if (pinned.Contains(file.Name)) continue;
                        long length = file.Length;
                        file.Delete();
                        total -= length;
                    }
                }
                if (total > limit) return false;
                PackageStore.Write(path, verified);
                return true;
            }
        }
    }
}
