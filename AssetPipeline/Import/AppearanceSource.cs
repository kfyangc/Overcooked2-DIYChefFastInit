using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace OC2DIYChef
{
    // Only immutable strings and a pure part-name predicate cross the Unity thread boundary.
    internal sealed class AppearanceSource
    {
        internal const byte ResourceFormatVersion = 2;
        internal readonly string DirectoryPath, Body, Hat;
        internal readonly Predicate<string> Allows;
        internal volatile string Hash, Error, PackageHash, ProtocolV1PackageHash;
        internal string Hint;

        internal AppearanceSource(string path, string body, string hat, Predicate<string> allowsPart)
        {
            DirectoryPath = path;
            Body = body;
            Hat = hat;
            Allows = allowsPart;
        }

        internal static string Resolve(Dictionary<string, string> files, string prefix, string part, string extension)
        {
            if (files.ContainsKey(prefix + part + extension)) return part;
            if (part.StartsWith("Body_", StringComparison.Ordinal) && files.ContainsKey(prefix + "Body" + extension))
                return "Body";
            return "Head";
        }

        static void Add(BinaryWriter writer, Dictionary<string, byte[]> hashes, string path)
        {
            byte[] digest;
            if (!hashes.TryGetValue(path, out digest))
            {
                using (var input = File.OpenRead(path)) digest = AssetHash.Compute(input);
                hashes.Add(path, digest);
            }
            writer.Write(digest);
        }

        internal List<string> Parts(Dictionary<string, string> files)
        {
            var meshes = new List<string>();
            foreach (string path in Directory.GetFiles(DirectoryPath))
            {
                string part = Path.GetFileNameWithoutExtension(path);
                string extension = Path.GetExtension(path).ToLowerInvariant();
                files[part + extension] = path;
                if (extension == ".obj" && (Hat == null ? Allows(part) : part == Hat)) meshes.Add(part);
            }
            if (meshes.Count == 0) throw new FormatException("No usable mesh");
            meshes.Sort(StringComparer.Ordinal);
            return meshes;
        }

        internal string Compute()
        {
            var files = new Dictionary<string, string>(StringComparer.Ordinal);
            var meshes = Parts(files);
            var hashes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            using (AssetHash.BeginBatch())
            using (var bytes = new MemoryStream())
            using (var writer = new BinaryWriter(bytes, Encoding.UTF8))
            {
                writer.Write(ResourceFormatVersion);
                writer.Write(Hat != null);
                writer.Write(Body ?? "");
                writer.Write(meshes.Count);
                foreach (string part in meshes)
                {
                    // A hat's filenames follow its directory, so use a fixed role on the wire.
                    writer.Write(Hat == null ? part : "Hat");
                    Add(writer, hashes, files[part + ".obj"]);
                    string texture = Hat ?? Resolve(files, "t_", part, ".png");
                    string material = Hat ?? Resolve(files, "m_", part, ".txt");
                    writer.Write(Hat == null ? texture : "Hat");
                    Add(writer, hashes, files["t_" + texture + ".png"]);
                    writer.Write(Hat == null ? material : "Hat");
                    Add(writer, hashes, files["m_" + material + ".txt"]);
                }
                writer.Flush();
                return Convert.ToBase64String(AssetHash.Compute(bytes.ToArray()));
            }
        }
    }

    // Disk entries only influence scan order. A hint can never satisfy a peer's request
    // until this process has verified the current bytes, including same-time edits.
    internal sealed class SourceIndex
    {
        readonly List<AppearanceSource> pending;
        readonly string file;
        readonly HashSet<string> wanted = new HashSet<string>();
        volatile bool stopped;
        internal volatile bool Completed;

        internal SourceIndex(IEnumerable<AppearanceSource> sources, string root)
        {
            pending = new List<AppearanceSource>(sources);
            file = Path.Combine(Path.Combine(root, "catalog"), "sources.tsv");
        }

        internal void Start()
        {
            new Thread(Scan) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "DIYChef index" }.Start();
        }

        internal void Stop() { stopped = true; }

        internal void Prioritize(string hash)
        {
            lock (pending) if (!Completed && wanted.Count < 64) wanted.Add(hash);
        }

        static string Key(AppearanceSource source)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(source.DirectoryPath));
        }

        void LoadHints()
        {
            if (!File.Exists(file) || new FileInfo(file).Length > 8388608) return;
            var hints = new Dictionary<string, string>();
            foreach (string row in File.ReadAllLines(file))
            {
                int split = row.IndexOf('\t');
                if (split == 44) hints[row.Substring(split + 1)] = row.Substring(0, split);
            }
            foreach (var item in pending) hints.TryGetValue(Key(item), out item.Hint);
        }

        void Save(List<string> rows)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllLines(temp, rows.ToArray());
                if (stopped) return;
                if (File.Exists(file)) File.Replace(temp, file, null);
                else File.Move(temp, file);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal void Scan()
        {
            try
            {
                try { LoadHints(); } catch (Exception) { /* A cold scan needs no index. */ }
                var rows = new List<string>();
                pending.Reverse();
                while (!stopped && pending.Count > 0)
                {
                    int next = pending.Count - 1;
                    lock (pending)
                    {
                        if (wanted.Count != 0)
                            for (int i = next; i >= 0; i--)
                                if (pending[i].Hint != null && wanted.Remove(pending[i].Hint)) { next = i; break; }
                    }
                    var source = pending[next];
                    pending.RemoveAt(next);
                    try
                    {
                        source.Hash = source.Compute();
                        rows.Add(source.Hash + "\t" + Key(source));
                    }
                    catch (Exception error) { source.Error = error.Message; }
                }
                if (!stopped) try { Save(rows); } catch (Exception) { /* Read-only caches are optional. */ }
            }
            finally { Completed = true; }
        }
    }
}
