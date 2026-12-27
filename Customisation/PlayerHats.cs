using BepInEx.Configuration;
using System;
using System.Collections.Generic;
using Team17.Online;
using UnityEngine;

namespace OC2DIYChef
{
    // A user binding belongs to the rendered instance, never to a shared avatar prefab.
    public sealed class PlayerHatOwner : MonoBehaviour
    {
        internal User User;
        internal bool DefaultOnly;
        // Null follows the current file. A preview may explicitly show a disabled
        // row's saved hat, including the empty string for a native default.
        internal string PreviewHat;
        // The bound user selected a DIY chef this machine does not have, so the rendered
        // avatar is that user's default chef: its hat follows that user's prefer.txt
        // entry and must ignore the per-player slot override.
        internal bool DefaultFallback;
        internal GameObject AppliedModel;
        internal string AppliedHat;
        internal HatMeshVisibility.VisState DefaultState = HatMeshVisibility.VisState.Fancy;
    }

    // Everything a viewer needs to render a peer's hats: the slot override plus the
    // peer's prefer.txt resolutions for the chef they currently render and for their
    // default chef, which stands in wherever that chef is missing on this machine.
    internal sealed class PeerHats
    {
        public string Slot = PlayerHats.Inherit;
        public string Chef = "";
        public string Default = "";
    }

    internal static class PlayerHats
    {
        internal const string Inherit = "@default";
        static ConfigFile config;
        static object configTag;
        static bool applying;
        static readonly Dictionary<string, ConfigEntry<string>> preferences = new Dictionary<string, ConfigEntry<string>>();
        static readonly Dictionary<string, PeerHats> remote = new Dictionary<string, PeerHats>();
        static readonly List<PlayerHatOwner> owners = new List<PlayerHatOwner>();

        internal static void Configure(ConfigFile file, object hiddenTag = null) { config = file; configTag = hiddenTag; }
        static string Key(User.MachineID machine, EngagementSlot slot, User.SplitStatus split)
        { return machine + ":" + (int)slot + ":" + (int)split; }
        internal static string Key(User user) { return Key(user.Machine, user.Engagement, user.Split); }
        static ConfigEntry<string> Preference(User user)
        {
            string key = "Player" + (int)user.Engagement + "Split" + (int)user.Split;
            ConfigEntry<string> entry;
            if (!preferences.TryGetValue(key, out entry))
            {
                const string description = "Hat for this local input slot: @default uses prefer.txt; None removes the hat.";
                preferences[key] = entry = configTag != null
                    ? config.Bind("PlayerHats", key, Inherit, new ConfigDescription(description, null, configTag))
                    : config.Bind("PlayerHats", key, Inherit, description);
            }
            return entry;
        }

        internal static string Get(User user)
        {
            if (user == null) return Inherit;
            if (user.IsLocal && config != null) return Preference(user).Value;
            PeerHats peer;
            return remote.TryGetValue(Key(user), out peer) ? peer.Slot : Inherit;
        }

        internal static void Set(User user, string hat, bool send = true)
        {
            if (user == null || !user.IsLocal || !Available(hat)) return;
            if (config != null) Preference(user).Value = hat;
            remote[Key(user)] = new PeerHats { Slot = hat };
            Invalidate();
            if (send) PlayerHatNetwork.Send(user);
        }

        internal static void Receive(User user, string slot, string chef, string defaultHat)
        {
            Receive(user.Machine, user.Engagement, user.Split, slot, chef, defaultHat);
        }

        internal static void Receive(User.MachineID machine, EngagementSlot slot, User.SplitStatus split,
            string slotHat, string chefHat, string defaultHat)
        {
            string key = Key(machine, slot, split);
            PeerHats previous;
            if (remote.TryGetValue(key, out previous) && previous.Slot == slotHat &&
                previous.Chef == chefHat && previous.Default == defaultHat) return;
            remote[key] = new PeerHats { Slot = slotHat, Chef = chefHat, Default = defaultHat };
            Invalidate();
        }

        internal static void Remove(User user) { RemoveKey(Key(user)); }
        internal static void RemoveKey(string key) { if (remote.Remove(key)) Invalidate(); }

        internal static void ClearRemote() { remote.Clear(); Invalidate(); }

        internal static void Cycle(User user, int step)
        {
            var choices = Choices();
            int index = Math.Max(0, choices.IndexOf(Get(user)));
            Set(user, choices[(index + step % choices.Count + choices.Count) % choices.Count]);
        }

        internal static List<string> Choices()
        {
            var result = new List<string> { Inherit, "None", "Fancy", "Santa", "Baseballcap" };
            foreach (var hat in DIYChefCustomisation.diyHats)
            {
                if (hat.Downloaded) continue;
                string name = hat.HatName.Substring(4);
                if (!result.Contains(name)) result.Add(name);
            }
            return result;
        }

        static bool Available(string hat)
        {
            if (hat == Inherit || hat == "None" || hat == "Fancy" || hat == "Santa" || hat == "Baseballcap") return true;
            return DIYChefCustomisation.diyHats.Exists(item => item.HatName == "Hat_" + hat);
        }

        // The outgoing view of a user's hats: local users report fresh resolutions,
        // peer values are already resolved against this machine's installed catalog.
        internal static PeerHats Compose(User user)
        {
            if (user == null) return new PeerHats();
            if (!user.IsLocal)
            {
                PeerHats stored;
                return remote.TryGetValue(Key(user), out stored) ? stored : new PeerHats();
            }
            string head = SelectedChefHead(user);
            return new PeerHats
            {
                Slot = Get(user),
                Chef = head == "" ? "" : Prefer(head),
                Default = DIYChefCustomisation.defaultChefHead == "" ? "" : Prefer(DIYChefCustomisation.defaultChefHead),
            };
        }

        static string SelectedChefHead(User user)
        {
            int player = ClientUserSystem.m_Users.FindIndex(x => x == user);
            if (player >= 0 && player < DIYChefCustomisation.userDIYChefID.Length)
            {
                var chef = DIYChefCustomisation.diyChefs.Find(x => x.LocalID == DIYChefCustomisation.userDIYChefID[player]);
                if (chef != null) return chef.HeadName;
            }
            var data = user.SelectedChefData;
            return data == null || data.Character == null ? "" : data.Character.HeadName;
        }

        // A selected DIY chef missing on this machine renders that user's default chef.
        static bool MissingSelectedDIYChef(User user)
        {
            int player = ClientUserSystem.m_Users.FindIndex(x => x == user);
            if (player < 0 || player >= DIYChefCustomisation.userDIYChefID.Length) return false;
            int id = DIYChefCustomisation.userDIYChefID[player];
            return id != ChefIdentity.Official && DIYChefCustomisation.diyChefs.Find(x => x.LocalID == id) == null;
        }

        static string Prefer(string head)
        {
            var pairs = DIYChefCustomisation.preferredChefs;
            if (pairs != null)
                foreach (var pair in pairs) if (pair.Key == head) return pair.Value;
            return "";
        }

        // A peer's resolution applies as-is; a hat missing here shows the game's
        // remembered default state. Peers without a declaration keep their native hats.
        static string PeerHat(User user, bool defaultChef)
        {
            PeerHats peer;
            if (!remote.TryGetValue(Key(user), out peer)) return "";
            string hat = defaultChef ? peer.Default : peer.Chef;
            return hat != "" && hat != Inherit && Available(hat) ? hat : "";
        }

        internal static string Resolve(GameObject actor, string head)
        {
            var owner = actor.GetComponent<PlayerHatOwner>();
            if (owner == null) return Prefer(head);
            if (owner.DefaultOnly) return owner.PreviewHat ?? Prefer(head);
            User user = owner.User;
            if (owner.DefaultFallback)
                return user != null && !user.IsLocal ? PeerHat(user, true) : Prefer(head);
            string hat = Get(user);
            if (hat != Inherit && Available(hat)) return hat;
            return user != null && !user.IsLocal ? PeerHat(user, false) : Prefer(head);
        }

        internal static void Bind(GameObject actor, User user, bool defaultOnly = false, string previewHat = null)
        {
            var owner = actor.GetComponent<PlayerHatOwner>();
            if (owner == null) { owner = actor.AddComponent<PlayerHatOwner>(); owners.Add(owner); }
            owner.User = user;
            if (owner.DefaultOnly != defaultOnly) owner.AppliedModel = null;
            owner.DefaultOnly = defaultOnly;
            owner.PreviewHat = previewHat;
            owner.DefaultFallback = !defaultOnly && user != null && MissingSelectedDIYChef(user);
        }

        internal static void RememberDefault(GameObject actor, HatMeshVisibility.VisState state)
        {
            var owner = actor.GetComponent<PlayerHatOwner>();
            if (!applying && owner != null) owner.DefaultState = state;
        }

        internal static void BindThumbnail(GameObject actor, string hat = null)
        {
            Bind(actor, null, true, hat);
        }

        static void Invalidate()
        {
            foreach (var owner in owners) if (owner != null) owner.AppliedModel = null;
        }

        internal static void Update()
        {
            for (int i = owners.Count - 1; i >= 0; i--)
            {
                var owner = owners[i];
                if (owner == null) { owners.RemoveAt(i); continue; }
                if (owner.DefaultOnly || !owner.gameObject.activeInHierarchy) continue;
                var replacer = owner.GetComponent<ChefMeshReplacer>();
                if (replacer == null || replacer.ChefModel == null || replacer.GetChefData() == null) continue;
                string hat = Resolve(owner.gameObject, replacer.GetChefData().Character.HeadName);
                if (owner.AppliedModel == replacer.ChefModel && owner.AppliedHat == hat) continue;
                var custom = DIYChefCustomisation.diyHats.Find(x => x.HatName == "Hat_" + hat);
                if (custom != null && custom.prefab == null)
                {
                    if (!custom.Resources.Failed(ChefMeshReplacer.ChefModelType.FrontEnd)) ChefLoading.RequestHat(custom);
                    continue;
                }
                var frontend = owner.GetComponent<FrontendChef>();
                var visibility = owner.GetComponent<HatMeshVisibility>();
                var state = owner.DefaultState;
                applying = true;
                try
                {
                    if (frontend != null) frontend.SetChefHat(state);
                    else
                    {
                        HatData.SetChefHat(owner.gameObject, ref state);
                        if (visibility != null) visibility.Setup(state);
                    }
                }
                finally { applying = false; }
                owner.AppliedModel = replacer.ChefModel;
                owner.AppliedHat = hat;
            }
        }

        internal static void Shutdown() { owners.Clear(); remote.Clear(); preferences.Clear(); config = null; configTag = null; applying = false; }
    }
}
