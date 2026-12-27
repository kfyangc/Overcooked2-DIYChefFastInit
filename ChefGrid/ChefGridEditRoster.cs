using System;
using System.Collections.Generic;

namespace OC2DIYChef
{
    // The editor uses directory keys on disk, but shares preview identities with
    // the player grid. A render name can differ from its DIY folder name.
    internal sealed class ChefGridEditRoster
    {
        internal readonly List<ChefGridEntry> Enabled = new List<ChefGridEntry>();
        internal readonly List<ChefGridEntry> Disabled = new List<ChefGridEntry>();
        internal readonly string Source;
        internal readonly bool Lobby;
        readonly string baseline;
        readonly Dictionary<ChefGridEntry, string> keys = new Dictionary<ChefGridEntry, string>();
        readonly List<string> hats;
        readonly int officialCount;

        internal ChefGridEditRoster(string source, ChefAvatarData[] all, ChefAvatarData[] unlocked,
            Dictionary<string, DIYChefAvatarData> installed, List<string> hatChoices,
            IEnumerable<ChefGridEntry> existing)
        {
            Source = baseline = source;
            var doc = ChefPreferenceDocument.Parse(source);
            Lobby = doc.LobbySwitch;
            hats = hatChoices;
            var retained = new Dictionary<ChefAvatarData, ChefGridEntry>();
            foreach (var entry in existing)
                if (!entry.Locked) retained[entry.Avatar] = entry;

            var originals = new Dictionary<string, ChefAvatarData>(StringComparer.Ordinal);
            var available = new List<string>();
            foreach (var avatar in unlocked)
            {
                string key = avatar.HeadName;
                if (originals.ContainsKey(key) || installed.ContainsKey(key)) continue;
                originals.Add(key, avatar);
                available.Add(key);
            }
            if (doc.Chefs.Length == 0 && available.Count > 0)
            {
                // A missing/empty file implicitly enables the unlocked originals.
                // Materialize them only for the first roster edit, never on open.
                baseline += Environment.NewLine + string.Join(Environment.NewLine, available.ToArray());
                doc = ChefPreferenceDocument.Parse(baseline);
            }

            var officialNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var avatar in all) officialNames.Add(avatar.HeadName);
            var customKeys = new List<string>();
            foreach (string key in installed.Keys)
                if (!officialNames.Contains(key) && key.IndexOfAny(new[] { ' ', '\t' }) < 0 &&
                    ChefPreferenceDocument.Parse(key).Chefs.Length == 1)
                    customKeys.Add(key);
            customKeys.Sort(StringComparer.OrdinalIgnoreCase);
            available.AddRange(customKeys);

            var enabled = new HashSet<ChefAvatarData>();
            foreach (var pair in doc.Chefs)
            {
                ChefAvatarData avatar;
                DIYChefAvatarData custom;
                if (installed.TryGetValue(pair.Key, out custom) && !officialNames.Contains(pair.Key)) avatar = custom;
                else if (!originals.TryGetValue(pair.Key, out avatar)) continue;
                if (!enabled.Add(avatar)) continue;
                if (!(avatar is DIYChefAvatarData)) officialCount++;
                Enabled.Add(Entry(avatar, pair.Key, pair.Value, retained));
            }

            var saved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in ChefPreferenceDocument.ParseDisabled(source).Chefs)
                if (!saved.ContainsKey(pair.Key)) saved.Add(pair.Key, pair.Value);
            foreach (var key in available)
            {
                ChefAvatarData avatar;
                if (!originals.TryGetValue(key, out avatar)) avatar = installed[key];
                if (enabled.Contains(avatar)) continue;
                string hat;
                saved.TryGetValue(key, out hat);
                Disabled.Add(Entry(avatar, key, hat ?? "", retained));
            }
        }

        ChefGridEntry Entry(ChefAvatarData avatar, string key, string hat,
            Dictionary<ChefAvatarData, ChefGridEntry> retained)
        {
            if (!hats.Contains(hat)) hat = "";
            ChefGridEntry entry;
            if (!retained.TryGetValue(avatar, out entry) || entry.Hat != hat)
            {
                var diy = avatar as DIYChefAvatarData;
                entry = new ChefGridEntry { Avatar = avatar, Hat = hat,
                    CustomID = diy == null ? ChefIdentity.Official : diy.LocalID };
            }
            keys.Add(entry, key);
            return entry;
        }

        internal ChefGridEntry Find(ChefAvatarData avatar)
        {
            return Enabled.Find(e => e.Avatar == avatar) ?? Disabled.Find(e => e.Avatar == avatar) ??
                (Enabled.Count > 0 ? Enabled[0] : Disabled.Count > 0 ? Disabled[0] : null);
        }

        internal bool CanDisable(ChefGridEntry entry)
        {
            return Enabled.Count > 1 && (entry.CustomID != ChefIdentity.Official || officialCount > 1);
        }

        internal string Toggle(ChefGridEntry entry)
        {
            bool active = Enabled.Contains(entry);
            if (active && !CanDisable(entry)) return Source;
            return ChefPreferenceDocument.Edit(baseline, keys[entry], disable: active);
        }

        internal string Move(ChefGridEntry entry, int target)
        {
            int index = Enabled.IndexOf(entry);
            if (index < 0 || target < 0 || target >= Enabled.Count || target == index) return Source;
            // Insertion before the next item also moves a row to the very end.
            int before = target > index ? target + 1 : target;
            return ChefPreferenceDocument.Edit(baseline, keys[entry],
                before: before < Enabled.Count ? keys[Enabled[before]] : "");
        }

        internal string ChangeHat(ChefGridEntry entry, int step)
        {
            if (!Enabled.Contains(entry)) return Source;
            int next = step == 0 ? 0 : (hats.IndexOf(entry.Hat) + step + hats.Count) % hats.Count;
            return ChefPreferenceDocument.Edit(baseline, keys[entry], hat: hats[next]);
        }
    }
}
