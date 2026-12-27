using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace OC2DIYChef
{
    internal sealed class ChefPreferenceDocument
    {
        const string LobbySwitchPrefix = "LOBBYSWITCHCHEF=";
        const string PrivateHatPrefix = "PRIVATE_HAT=";
        const string PrivateToken = "PRIVATE";
        const string DisabledPrefix = "# DIYChef-OFF ";

        internal KeyValuePair<string, string>[] Chefs;
        internal bool LobbySwitch;
        internal HashSet<string> PrivateChefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal HashSet<string> PrivateHats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal static string NormalizeHatKey(string hat)
        {
            if (string.IsNullOrEmpty(hat)) return "";
            string trimmed = hat.Trim();
            if (trimmed.StartsWith("Hat_", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(4);
            if (string.Equals(trimmed, "Festive", StringComparison.OrdinalIgnoreCase)) return "Santa";
            if (string.Equals(trimmed, "Baseball", StringComparison.OrdinalIgnoreCase)) return "Baseballcap";
            return trimmed;
        }

        internal static bool IsNativeHat(string hat)
        {
            string normalized = NormalizeHatKey(hat);
            return normalized.Length == 0 ||
                string.Equals(normalized, "@default", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "None", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "Fancy", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "Santa", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "Baseballcap", StringComparison.OrdinalIgnoreCase);
        }

        internal static ChefPreferenceDocument Parse(string text)
        {
            var chefs = new List<KeyValuePair<string, string>>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = new ChefPreferenceDocument();
            using (var reader = new StringReader(text ?? ""))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//")) continue;
                    if (line.StartsWith(LobbySwitchPrefix))
                    {
                        result.LobbySwitch = line.Substring(LobbySwitchPrefix.Length).Trim() == "TRUE";
                        continue;
                    }
                    if (line.StartsWith(PrivateHatPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        string hatKey = NormalizeHatKey(line.Substring(PrivateHatPrefix.Length));
                        if (!IsNativeHat(hatKey)) result.PrivateHats.Add(hatKey);
                        continue;
                    }
                    var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (!seen.Add(parts[0])) continue;
                    string hat = "";
                    bool isPrivate = false;
                    for (int i = 1; i < parts.Length; i++)
                    {
                        string token = parts[i];
                        if (hat.Length == 0 && token.StartsWith("HAT=", StringComparison.Ordinal))
                        {
                            hat = token.Substring(4);
                            if (hat == "Festive") hat = "Santa";
                            if (hat == "Baseball") hat = "Baseballcap";
                        }
                        else if (string.Equals(token, PrivateToken, StringComparison.OrdinalIgnoreCase))
                        {
                            isPrivate = true;
                        }
                    }
                    chefs.Add(new KeyValuePair<string, string>(parts[0], hat));
                    if (isPrivate) result.PrivateChefs.Add(parts[0]);
                }
            }
            result.Chefs = chefs.ToArray();
            return result;
        }

        static string DetectNewLine(string text)
        {
            if (!string.IsNullOrEmpty(text) && text.IndexOf("\r\n", StringComparison.Ordinal) >= 0) return "\r\n";
            if (!string.IsNullOrEmpty(text) && text.IndexOf('\n') >= 0) return "\n";
            return Environment.NewLine;
        }

        static List<string> SplitLines(string text, out bool trailingNewLine)
        {
            var lines = new List<string>();
            trailingNewLine = false;
            if (string.IsNullOrEmpty(text)) return lines;
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    int end = i > start && text[i - 1] == '\r' ? i - 1 : i;
                    lines.Add(text.Substring(start, end - start));
                    start = i + 1;
                }
            }
            if (start < text.Length) lines.Add(text.Substring(start));
            else trailingNewLine = true;
            return lines;
        }

        static string JoinLines(List<string> lines, string newLine, bool trailingNewLine)
        {
            if (lines.Count == 0) return "";
            string joined = string.Join(newLine, lines.ToArray());
            return trailingNewLine ? joined + newLine : joined;
        }

        // Only the editor's own comments carry restorable outfits. Ordinary
        // comments must never become active preferences or preview requests.
        internal static ChefPreferenceDocument ParseDisabled(string text)
        {
            var saved = new StringBuilder();
            using (var reader = new StringReader(text ?? ""))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                    if (line.StartsWith(DisabledPrefix, StringComparison.Ordinal))
                        saved.AppendLine(line.Substring(DisabledPrefix.Length));
            }
            return Parse(saved.ToString());
        }

        // Move complete rows so privacy flags and unrecognised options travel with the chef.
        internal static string Edit(string text, string key = null, string before = null, string hat = null,
            bool disable = false, bool? lobby = null)
        {
            bool trailing;
            var lines = SplitLines(text, out trailing);
            if (lobby.HasValue)
            {
                string directive = LobbySwitchPrefix + (lobby.Value ? "TRUE" : "FALSE");
                int i = lines.FindLastIndex(line => line.TrimStart().StartsWith(LobbySwitchPrefix));
                if (i < 0) lines.Add(directive);
                else lines[i] = directive;
            }
            else
            {
                string row = null;
                int target = -1;
                for (int i = 0; i < lines.Count; i++)
                {
                    string raw = lines[i];
                    bool off = raw.StartsWith(DisabledPrefix, StringComparison.Ordinal);
                    string content = off ? raw.Substring(DisabledPrefix.Length) : raw;
                    var parsed = Parse(content);
                    if (parsed.Chefs.Length == 0) continue;
                    string name = parsed.Chefs[0].Key;
                    if (name == before && !off && target < 0) target = i;
                    if (name != key && !(off && string.Equals(name, key, StringComparison.OrdinalIgnoreCase))) continue;
                    if (disable)
                    {
                        if (!off) lines[i] = DisabledPrefix + raw;
                        continue;
                    }
                    if (off && (before != null || row != null)) continue;
                    if (hat != null)
                    {
                        if (off) continue;
                        var tokens = new List<string>(content.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
                        for (int j = tokens.Count - 1; j > 0; j--)
                            if (tokens[j].StartsWith("HAT=", StringComparison.Ordinal)) tokens.RemoveAt(j);
                        if (hat.Length > 0) tokens.Insert(1, "HAT=" + hat);
                        lines[i] = string.Join(" ", tokens.ToArray());
                        break;
                    }
                    if (row != null) { lines[i] = DisabledPrefix + raw; continue; }
                    row = content;
                    lines.RemoveAt(i--);
                }
                if (!disable && hat == null)
                    lines.Insert(target < 0 ? lines.Count : target, row ?? key);
            }
            return JoinLines(lines, DetectNewLine(text), trailing);
        }

        internal static string SetChefPrivateInText(string text, string chefKey, bool isPrivate, out bool changed)
        {
            changed = false;
            if (string.IsNullOrEmpty(chefKey)) return text ?? "";
            string source = text ?? "";
            string newLine = DetectNewLine(source);
            bool trailing;
            var lines = SplitLines(source, out trailing);
            for (int i = 0; i < lines.Count; i++)
            {
                string raw = lines[i];
                string trimmed = raw.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#") || trimmed.StartsWith("//") ||
                    trimmed.StartsWith(LobbySwitchPrefix) ||
                    trimmed.StartsWith(PrivateHatPrefix, StringComparison.OrdinalIgnoreCase))
                    continue;

                var parts = trimmed.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || !string.Equals(parts[0], chefKey, StringComparison.OrdinalIgnoreCase))
                    continue;

                int leadingCount = 0;
                while (leadingCount < raw.Length && (raw[leadingCount] == ' ' || raw[leadingCount] == '\t'))
                    leadingCount++;
                string leading = raw.Substring(0, leadingCount);

                bool hasPrivate = false;
                var kept = new List<string>(parts.Length + 1);
                kept.Add(parts[0]);
                for (int p = 1; p < parts.Length; p++)
                {
                    if (string.Equals(parts[p], PrivateToken, StringComparison.OrdinalIgnoreCase))
                    {
                        hasPrivate = true;
                        if (isPrivate) continue; // Re-append cleanly at end below.
                        continue;
                    }
                    kept.Add(parts[p]);
                }

                if (isPrivate == hasPrivate) return source;
                if (isPrivate) kept.Add(PrivateToken);

                string updatedLine = isPrivate && !hasPrivate
                    ? raw.TrimEnd(' ', '\t') + " " + PrivateToken
                    : leading + string.Join(" ", kept.ToArray());
                lines[i] = updatedLine;
                changed = true;
                return JoinLines(lines, newLine, trailing);
            }
            return source;
        }

        internal static string SetHatPrivateInText(string text, string hatName, bool isPrivate, out bool changed)
        {
            changed = false;
            string target = NormalizeHatKey(hatName);
            if (IsNativeHat(target)) return text ?? "";
            string source = text ?? "";
            string newLine = DetectNewLine(source);
            bool trailing;
            var lines = SplitLines(source, out trailing);
            int lastDirective = -1;
            bool found = false;

            for (int i = lines.Count - 1; i >= 0; i--)
            {
                string trimmed = lines[i].Trim();
                if (!trimmed.StartsWith(PrivateHatPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                if (lastDirective < 0) lastDirective = i;
                string existing = NormalizeHatKey(trimmed.Substring(PrivateHatPrefix.Length));
                if (string.Equals(existing, target, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    if (!isPrivate)
                    {
                        lines.RemoveAt(i);
                        changed = true;
                    }
                }
            }

            if (isPrivate && !found)
            {
                string entry = PrivateHatPrefix + target;
                if (lastDirective >= 0) lines.Insert(lastDirective + 1, entry);
                else lines.Add(entry);
                if (lines.Count == 1) trailing = true;
                changed = true;
            }

            return changed ? JoinLines(lines, newLine, trailing) : source;
        }
    }

    // Unscaled time is supplied by the caller; read/parse happens only once per
    // five seconds. Comparing content also detects same-size, same-time edits.
    internal sealed class ChefPreferenceFile
    {
        readonly string directory;
        string previousPath, previousText;
        bool observed;
        double nextCheck = double.NegativeInfinity;

        internal ChefPreferenceFile(string directory) { this.directory = directory; }

        internal void RetryNextCheck() { observed = false; }

        internal void RefreshNow()
        {
            nextCheck = double.NegativeInfinity;
            observed = false;
        }

        internal string ReadForEdit()
        {
            string path = ResolveExistingPath();
            return path == null ? "" : File.ReadAllText(path);
        }

        internal bool SaveEdit(string expected, string updated)
        {
            string path = ResolveExistingPath();
            bool bom = path != null && HasUtf8Bom(File.ReadAllBytes(path));
            if ((path == null ? "" : File.ReadAllText(path)) != expected) return false;
            string destination = path ?? Path.Combine(directory, "prefer.txt");
            string temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, updated, new UTF8Encoding(bom));
                if (path == null) File.Move(temp, destination);
                else File.Replace(temp, destination, null);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
            RefreshNow();
            return true;
        }

        string ResolveExistingPath()
        {
            string path = Path.Combine(directory, "prefer.txt");
            if (File.Exists(path)) return path;
            string legacy = Path.Combine(directory, "prefer.txt.txt");
            if (File.Exists(legacy)) return legacy;
            return null;
        }

        static bool HasUtf8Bom(byte[] raw)
        {
            return raw != null && raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF;
        }

        static void WriteAtomic(string path, string text, bool bom)
        {
            var encoding = new UTF8Encoding(bom);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, text, encoding);
                if (File.Exists(path))
                {
                    try { File.Replace(temp, path, null); return; }
                    catch (IOException) { }
                    catch (PlatformNotSupportedException) { }
                }
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch { }
                File.WriteAllText(path, text, encoding);
            }
        }

        internal bool TryUpdateChefPrivate(string chefKey, bool isPrivate, out ChefPreferenceDocument document)
        {
            document = null;
            string path = ResolveExistingPath();
            if (path == null) return false;
            byte[] raw = File.ReadAllBytes(path);
            bool bom = HasUtf8Bom(raw);
            string current = File.ReadAllText(path);
            bool changed;
            string updated = ChefPreferenceDocument.SetChefPrivateInText(current, chefKey, isPrivate, out changed);
            if (!changed)
            {
                document = ChefPreferenceDocument.Parse(current);
                previousPath = path;
                previousText = current;
                observed = true;
                return false;
            }
            WriteAtomic(path, updated, bom);
            document = ChefPreferenceDocument.Parse(updated);
            previousPath = path;
            previousText = updated;
            observed = true;
            return true;
        }

        internal bool TryUpdateHatPrivate(string hatName, bool isPrivate, out ChefPreferenceDocument document)
        {
            document = null;
            string path = ResolveExistingPath();
            bool bom = false;
            string current = "";
            if (path != null)
            {
                bom = HasUtf8Bom(File.ReadAllBytes(path));
                current = File.ReadAllText(path);
            }
            else if (!isPrivate)
            {
                return false;
            }
            else
            {
                path = Path.Combine(directory, "prefer.txt");
            }

            bool changed;
            string updated = ChefPreferenceDocument.SetHatPrivateInText(current, hatName, isPrivate, out changed);
            if (!changed)
            {
                document = ChefPreferenceDocument.Parse(current);
                previousPath = path;
                previousText = current;
                observed = true;
                return false;
            }
            WriteAtomic(path, updated, bom);
            document = ChefPreferenceDocument.Parse(updated);
            previousPath = path;
            previousText = updated;
            observed = true;
            return true;
        }

        internal bool TryRead(double now, out ChefPreferenceDocument document)
        {
            document = null;
            if (now < nextCheck) return false;
            nextCheck = now + 5;
            string path = ResolveExistingPath();
            // If an editor temporarily locks the file, propagate the IO error
            // without advancing the applied snapshot; the next poll retries it.
            string text = path == null ? "" : File.ReadAllText(path);
            if (observed && path == previousPath && text == previousText) return false;
            document = ChefPreferenceDocument.Parse(text);
            previousPath = path; previousText = text; observed = true;
            return true;
        }
    }
}
