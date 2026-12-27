using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace OC2DIYChef
{
    // Discovery is read-only. Only the player's confirmation may call Import.
    internal sealed class LegacyChefMigration
    {
        readonly string plugins, source, destination;
        readonly Func<string, bool> isLegacyPlugin;
        internal readonly string RelativePath;

        LegacyChefMigration(string plugins, string source, string destination, Func<string, bool> isLegacyPlugin)
        {
            this.plugins = plugins;
            this.source = source;
            this.destination = destination;
            this.isLegacyPlugin = isLegacyPlugin;
            RelativePath = source.Substring(plugins.Length + 1).Replace('\\', '/');
        }

        internal static LegacyChefMigration[] FindAll(string plugins, string destination,
            Func<string, bool> isLegacyPlugin, Action<string> warn = null)
        {
            plugins = Path.GetFullPath(plugins).TrimEnd(Path.DirectorySeparatorChar);
            destination = Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar);
            if (!destination.StartsWith(plugins + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                !SafeDestination(plugins, destination) || CurrentSettings(destination) == null)
                return new LegacyChefMigration[0];
            var found = new List<LegacyChefMigration>();
            var pending = new Stack<string>();
            pending.Push(plugins);
            while (pending.Count != 0)
            {
                string directory = pending.Pop();
                try
                {
                    if (Linked(directory) || directory.Equals(destination, StringComparison.OrdinalIgnoreCase)) continue;
                    if (directory != plugins &&
                        !destination.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    {
                        var candidate = new LegacyChefMigration(plugins, directory, destination, isLegacyPlugin);
                        if (candidate.Eligible(null)) found.Add(candidate);
                    }
                    foreach (string child in Directory.GetDirectories(directory))
                        if (!Path.GetFileName(child).Equals("Resources", StringComparison.OrdinalIgnoreCase)) pending.Push(child);
                }
                catch (IOException ex) { if (warn != null) warn(ex.Message); }
                catch (UnauthorizedAccessException ex) { if (warn != null) warn(ex.Message); }
            }
            found.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.RelativePath, b.RelativePath));
            return found.ToArray();
        }

        static bool SafePath(string plugins, string path)
        {
            for (var current = new DirectoryInfo(path); current != null; current = current.Parent)
            {
                if (Linked(current.FullName)) return false;
                if (current.FullName.Equals(plugins, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // An existing Resources junction can even point back at the legacy folder.
        // Archiving that folder would silently invalidate all "identical" models.
        static bool SafeDestination(string plugins, string destination)
        {
            if (!Directory.Exists(destination) || !SafePath(plugins, destination)) return false;
            string root = Path.Combine(destination, "Resources");
            if (!Directory.Exists(root)) return true;
            if (Linked(root)) return false;
            string hats = Path.Combine(root, "HATS");
            return !Directory.Exists(hats) || !Linked(hats);
        }

        internal static bool Linked(string path)
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }

        bool Eligible(List<string> originalFiles)
        {
            string path = Path.Combine(source, "prefer.txt");
            if (!File.Exists(path) && !File.Exists(path + ".txt") &&
                !Directory.Exists(Path.Combine(source, "Resources"))) return false;
            bool known = Path.GetFileName(source).Equals("OC2DIYChef", StringComparison.OrdinalIgnoreCase);
            // Only the old plugin's own entries may be archived. A renamed
            // parent may also contain a second installation or unrelated files.
            foreach (string item in Directory.GetFileSystemEntries(source))
            {
                string name = Path.GetFileName(item);
                if (Linked(item)) return false;
                if (Directory.Exists(item))
                {
                    if (!name.Equals("Resources", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!SafeResources(item)) return false;
                }
                else if (IsBinary(item))
                {
                    if (!isLegacyPlugin(item)) return false;
                    known = true;
                }
                else if (!name.Equals("prefer.txt", StringComparison.OrdinalIgnoreCase) &&
                    !name.Equals("prefer.txt.txt", StringComparison.OrdinalIgnoreCase) &&
                    !name.Equals("official-all.txt", StringComparison.OrdinalIgnoreCase)) continue;
                if (originalFiles != null) originalFiles.Add(item);
            }
            string list = OldList();
            if (list != null)
            {
                var doc = ChefPreferenceDocument.Parse(File.ReadAllText(list));
                foreach (var chef in doc.Chefs)
                    if (known || (chef.Key.StartsWith("Chef_", StringComparison.Ordinal) && chef.Key.Length > 5) ||
                        chef.Value.Length != 0) return true;
            }
            return LegacyChefResources.HasAssets(source, known);
        }

        static bool IsBinary(string path)
        {
            return path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith(".dll.disabled", StringComparison.OrdinalIgnoreCase);
        }

        static bool SafeResources(string directory)
        {
            foreach (string path in Directory.GetFileSystemEntries(directory))
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.ReparsePoint) != 0) return false;
                if ((attributes & FileAttributes.Directory) != 0)
                {
                    if (!SafeResources(path)) return false;
                }
                else if (IsBinary(path)) return false;
            }
            return true;
        }

        // Both names are accepted by the game. An empty primary must not obscure
        // a real list in the double-extension file when deciding whether to migrate.
        static string CurrentSettings(string destination)
        {
            string path = Path.Combine(destination, "prefer.txt");
            string settings = "";
            foreach (string file in new[] { path, path + ".txt" })
            {
                if (!File.Exists(file)) continue;
                if (Linked(file)) return null;
                string text = File.ReadAllText(file);
                if (ChefPreferenceDocument.Parse(text).Chefs.Length != 0) return null;
                if (settings.Length == 0 && text.Trim().Length != 0) settings = text;
            }
            return settings;
        }

        string OldList()
        {
            string path = Path.Combine(source, "prefer.txt");
            string alternate = path + ".txt";
            if (!File.Exists(path)) return File.Exists(alternate) ? alternate : null;
            if (File.Exists(alternate) && ChefPreferenceDocument.Parse(File.ReadAllText(path)).Chefs.Length == 0 &&
                ChefPreferenceDocument.Parse(File.ReadAllText(alternate)).Chefs.Length > 0) return alternate;
            return path;
        }

        static void Move(string from, string to)
        {
            if (Directory.Exists(from)) Directory.Move(from, to);
            else File.Move(from, to);
        }

        void Archive(List<string> originals, string backup, string pending, string settings)
        {
            bool whole = new HashSet<string>(originals, StringComparer.OrdinalIgnoreCase)
                .SetEquals(Directory.GetFileSystemEntries(source));
            int moved = 0;
            try
            {
                if (whole) Directory.Move(source, backup);
                else
                {
                    Directory.CreateDirectory(backup);
                    foreach (var file in originals)
                    {
                        Move(file, Path.Combine(backup, Path.GetFileName(file)));
                        moved++;
                    }
                }
                if (CurrentSettings(destination) != settings) throw new IOException("Current roster changed.");
                if (pending == null) return;
                string current = Path.Combine(destination, "prefer.txt");
                if (File.Exists(current)) File.Replace(pending, current, backup + ".prefer.txt");
                else File.Move(pending, current);
            }
            catch
            {
                if (whole && Directory.Exists(backup)) Directory.Move(backup, source);
                while (moved > 0)
                {
                    string file = originals[--moved];
                    Move(Path.Combine(backup, Path.GetFileName(file)), file);
                }
                throw;
            }
        }

        internal string Import()
        {
            var originals = new List<string>();
            if (!Directory.Exists(source) || !SafePath(plugins, source) || !SafeDestination(plugins, destination) ||
                !Eligible(originals)) return null;
            string list = OldList();
            string settings = CurrentSettings(destination);
            if (settings == null) return null;
            string root = Directory.GetParent(plugins).FullName;
            string backups = Path.Combine(root, "plugin-backups");
            Directory.CreateDirectory(backups);
            if (Linked(backups)) throw new IOException("Backup location is linked.");
            string backup = Path.Combine(backups, "OC2DIYChef-" + Guid.NewGuid().ToString("N"));
            string stage = backup + ".tmp";
            Directory.CreateDirectory(stage);
            string pending = Path.Combine(stage, "prefer.txt");
            var resources = new LegacyChefResources(stage, destination);
            try
            {
                resources.Prepare(source);
                if (list != null)
                {
                    string original = File.ReadAllText(list);
                    string text = resources.Remap(original);
                    if (settings.Length != 0)
                        text += (text.EndsWith("\n") ? "" : Environment.NewLine) + settings;
                    if (text == original) File.Copy(list, pending);
                    else File.WriteAllText(pending, text, new UTF8Encoding(true));
                }
                if (!SafeDestination(plugins, destination) || CurrentSettings(destination) != settings) return null;
                // Publish only complete resource folders. The list goes last so
                // the hot-reload poll never sees a chef before its files arrive.
                resources.Publish();
                Archive(originals, backup, list == null ? null : pending, settings);
                return backup;
            }
            catch
            {
                resources.Rollback();
                throw;
            }
            finally
            {
                try { Directory.Delete(stage, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
