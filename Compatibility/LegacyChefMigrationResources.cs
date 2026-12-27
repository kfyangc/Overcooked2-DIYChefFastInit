using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace OC2DIYChef
{
    internal sealed class LegacyChefResources
    {
        readonly string stage, target;
        readonly List<KeyValuePair<string, string>> folders = new List<KeyValuePair<string, string>>();
        readonly Dictionary<string, string> chefs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> hats = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly List<string> created = new List<string>();
        byte[] first, second;
        int published;

        internal LegacyChefResources(string stage, string destination)
        {
            this.stage = stage;
            target = Path.Combine(destination, "Resources");
        }

        static IEnumerable<DirectoryInfo> Folders(string source)
        {
            var root = new DirectoryInfo(Path.Combine(source, "Resources"));
            if (!root.Exists) yield break;
            foreach (var child in root.GetDirectories())
            {
                if (child.Name.Equals("HATS", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var hat in child.GetDirectories()) yield return hat;
                }
                else yield return child;
            }
        }

        internal static bool HasAssets(string source, bool known)
        {
            foreach (var folder in Folders(source))
            {
                if (known && folder.GetFiles().Length != 0) return true;
                if (folder.Parent.Name.Equals("HATS", StringComparison.OrdinalIgnoreCase))
                {
                    if (File.Exists(Path.Combine(folder.FullName, folder.Name + ".obj")) &&
                        File.Exists(Path.Combine(folder.FullName, "m_" + folder.Name + ".txt")) &&
                        File.Exists(Path.Combine(folder.FullName, "t_" + folder.Name + ".png"))) return true;
                }
                else if (File.Exists(Path.Combine(folder.FullName, "INFO")) &&
                    (File.Exists(Path.Combine(folder.FullName, "Head.obj")) ||
                    (File.Exists(Path.Combine(folder.FullName, "m_Head.txt")) &&
                    File.Exists(Path.Combine(folder.FullName, "t_Head.png"))))) return true;
            }
            return false;
        }

        internal void Prepare(string source)
        {
            var originals = new List<DirectoryInfo>(Folders(source));
            var installedChefs = Entries(target);
            var installedHats = Entries(Path.Combine(target, "HATS"));
            var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var folder in originals) reserved.Add(folder.FullName);
            foreach (var folder in originals)
            {
                bool hat = folder.Parent.Name.Equals("HATS", StringComparison.OrdinalIgnoreCase);
                string parent = hat ? Path.Combine(target, "HATS") : target;
                var installed = hat ? installedHats : installedChefs;
                var names = hat ? hats : chefs;
                string name = folder.Name;
                string final = Path.Combine(parent, name);
                string existing;
                if (installed.TryGetValue(name, out existing))
                {
                    if (Directory.Exists(existing) && Identical(folder, existing))
                    {
                        // Hat lookup in the game uses the actual case on disk.
                        string spelling = Path.GetFileName(existing);
                        if (spelling != name) names.Add(name, spelling);
                        continue;
                    }
                    int suffix = 1;
                    do
                    {
                        name = folder.Name + "_legacy" + (suffix == 1 ? "" : suffix.ToString());
                        final = Path.Combine(parent, name);
                        suffix++;
                    } while (installed.ContainsKey(name) ||
                        !reserved.Add(Path.Combine(folder.Parent.FullName, name)));
                    names.Add(folder.Name, name);
                }
                string temporary = Path.Combine(stage, folders.Count.ToString());
                CopyFolder(folder, temporary, hat ? name : null);
                folders.Add(new KeyValuePair<string, string>(temporary, final));
            }
        }

        static Dictionary<string, string> Entries(string path)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(path))
            {
                if (LegacyChefMigration.Linked(path)) throw new IOException("Linked resource folder.");
                foreach (var entry in Directory.GetFileSystemEntries(path)) result.Add(Path.GetFileName(entry), entry);
            }
            return result;
        }

        // Compare actual bytes: distributed sample assets may have different timestamps.
        bool Identical(DirectoryInfo old, string current)
        {
            var existing = Entries(current);
            var items = old.GetFileSystemInfos();
            if (items.Length != existing.Count) return false;
            foreach (var item in items)
            {
                string path;
                if (!existing.TryGetValue(item.Name, out path)) return false;
                if (item is DirectoryInfo)
                {
                    if (!Directory.Exists(path) || !Identical((DirectoryInfo)item, path)) return false;
                    continue;
                }
                if (!File.Exists(path) || LegacyChefMigration.Linked(path) ||
                    ((FileInfo)item).Length != new FileInfo(path).Length) return false;
                using (var a = File.OpenRead(item.FullName))
                using (var b = File.OpenRead(path))
                {
                    if (first == null) { first = new byte[32768]; second = new byte[32768]; }
                    int count;
                    while ((count = a.Read(first, 0, first.Length)) != 0)
                    {
                        if (b.Read(second, 0, count) != count) return false;
                        for (int i = 0; i < count; i++) if (first[i] != second[i]) return false;
                    }
                }
            }
            return true;
        }

        static void CopyFolder(DirectoryInfo from, string to, string hat)
        {
            Directory.CreateDirectory(to);
            foreach (var file in from.GetFiles())
            {
                string name = file.Name;
                if (hat != null && hat != from.Name)
                {
                    if (name.Equals(from.Name + ".obj", StringComparison.OrdinalIgnoreCase)) name = hat + ".obj";
                    if (name.Equals("m_" + from.Name + ".txt", StringComparison.OrdinalIgnoreCase)) name = "m_" + hat + ".txt";
                    if (name.Equals("t_" + from.Name + ".png", StringComparison.OrdinalIgnoreCase)) name = "t_" + hat + ".png";
                }
                file.CopyTo(Path.Combine(to, name));
            }
            foreach (var child in from.GetDirectories()) CopyFolder(child, Path.Combine(to, child.Name), null);
        }

        internal string Remap(string text)
        {
            if (chefs.Count == 0 && hats.Count == 0) return text;
            // Keep comments, layout, line endings and unknown options verbatim.
            return Regex.Replace(text, @"[^\r\n]+", line =>
            {
                const string disabled = "# DIYChef-OFF ";
                string prefix = line.Value.StartsWith(disabled, StringComparison.Ordinal) ? disabled : "";
                string row = line.Value.Substring(prefix.Length);
                if (row.TrimStart().StartsWith("#") || row.TrimStart().StartsWith("//")) return line.Value;
                int index = 0;
                return prefix + Regex.Replace(row, @"[^ \t]+", match =>
                {
                    string value = match.Value;
                    string renamed;
                    bool first = index++ == 0;
                    string marker = first ? "PRIVATE_HAT=" : "HAT=";
                    if (value.StartsWith(marker, StringComparison.OrdinalIgnoreCase))
                    {
                        string key = value.Substring(marker.Length);
                        if (hats.TryGetValue(key, out renamed) ||
                            (first && hats.TryGetValue(ChefPreferenceDocument.NormalizeHatKey(key), out renamed)))
                            return marker + renamed;
                    }
                    return first && chefs.TryGetValue(value, out renamed) ? renamed : value;
                });
            });
        }

        internal void Publish()
        {
            foreach (var folder in folders)
            {
                EnsureDirectory(target);
                string parent = Path.GetDirectoryName(folder.Value);
                if (parent != target) EnsureDirectory(parent);
                Directory.Move(folder.Key, folder.Value);
                published++;
            }
        }

        void EnsureDirectory(string path)
        {
            if (Directory.Exists(path))
            {
                if (LegacyChefMigration.Linked(path)) throw new IOException("Linked resource directory.");
                return;
            }
            Directory.CreateDirectory(path);
            created.Add(path);
        }

        internal void Rollback()
        {
            while (published > 0)
            {
                var folder = folders[--published];
                Directory.Move(folder.Value, folder.Key);
            }
            for (int i = created.Count - 1; i >= 0; i--)
                if (Directory.GetFileSystemEntries(created[i]).Length == 0) Directory.Delete(created[i]);
        }
    }
}
