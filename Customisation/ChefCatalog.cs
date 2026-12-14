using System;
using System.Collections.Generic;
using System.IO;

namespace OC2DIYChef
{
    // Directory names are preference keys. Render names must be unique even
    // when two directories normalize to the same name or shadow a game avatar.
    internal sealed class ChefCatalog
    {
        internal readonly Dictionary<string, DIYChefAvatarData> Installed =
            new Dictionary<string, DIYChefAvatarData>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, TextKey> invalid =
            new Dictionary<string, TextKey>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> official;

        internal ChefCatalog(string root, IEnumerable<string> originals, List<DIYChefAvatarData> registered,
            Func<string, string, DIYChefAvatarData> create, Action<string> warn, bool refreshing = false)
        {
            official = new HashSet<string>(originals, StringComparer.Ordinal);
            var used = new HashSet<string>(official, StringComparer.OrdinalIgnoreCase);
            var previous = new Dictionary<string, DIYChefAvatarData>(StringComparer.OrdinalIgnoreCase);
            foreach (var chef in registered)
            {
                if (chef.DirectoryKey != null) previous.Add(chef.DirectoryKey, chef);
                used.Add(chef.HeadName);
            }
            if (!Directory.Exists(root)) return;
            var paths = Directory.GetDirectories(root);
            Array.Sort(paths, StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths)
            {
                string key = Path.GetFileName(path);
                if (string.Equals(key, "HATS", StringComparison.OrdinalIgnoreCase)) continue;
                if (!File.Exists(Path.Combine(path, "INFO")))
                {
                    invalid[key] = TextKey.DialogMissingInfo;
                    continue;
                }
                if (!File.Exists(Path.Combine(path, "t_Head.png")) || !File.Exists(Path.Combine(path, "m_Head.txt")))
                {
                    invalid[key] = TextKey.DialogMissingTexture;
                    continue;
                }

                DIYChefAvatarData avatar;
                if (!previous.TryGetValue(key, out avatar))
                {
                    string head = key.StartsWith("Chef_", StringComparison.Ordinal) ? key : "Chef_" + key;
                    while (!used.Add(head)) head = "Chef_" + head;
                    try { avatar = create(key, head); }
                    catch (Exception ex)
                    {
                        warn("Registration failed " + path + ": " + ex);
                        if (refreshing && (ex is IOException || ex is UnauthorizedAccessException)) throw;
                        continue;
                    }
                    avatar.LocalID = registered.Count;
                    registered.Add(avatar);
                }
                Installed.Add(key, avatar);
            }
        }

        internal KeyValuePair<string, string>[] Resolve(KeyValuePair<string, string>[] preferences,
            Predicate<string> validHat, Action<string> warn)
        {
            var choices = new List<KeyValuePair<string, string>>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pair in preferences)
            {
                string head = pair.Key;
                DIYChefAvatarData custom;
                if (Installed.TryGetValue(pair.Key, out custom))
                {
                    if (official.Contains(pair.Key))
                    {
                        warn(I18n.Format(TextKey.DialogNameConflict, pair.Key, "Resources/" + custom.DirectoryKey));
                        continue;
                    }
                    head = custom.HeadName;
                }
                else if (!official.Contains(pair.Key))
                {
                    TextKey error;
                    if (invalid.TryGetValue(pair.Key, out error)) warn(I18n.Format(error, pair.Key));
                    continue;
                }
                if (!seen.Add(head)) continue;
                string hat = pair.Value;
                if (!validHat(hat))
                {
                    warn(I18n.Format(TextKey.DialogHatInvalid, hat));
                    hat = "";
                }
                choices.Add(new KeyValuePair<string, string>(head, hat));
            }
            return choices.ToArray();
        }
    }
}
