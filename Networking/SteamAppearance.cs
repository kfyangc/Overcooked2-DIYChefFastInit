using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using Steamworks;
using Team17.Online;
using UnityEngine;
using Transport = Team17.Online.SteamOnlineMultiplayerSessionTransportCoordinator;

namespace OC2DIYChef
{
    internal static class SteamAppearance
    {
        const string V1Key = "oc2.diychef.appearance";
        const string V2Key = "oc2.diychef.appearance.v2";
        static Transport transport;
        static CSteamID lobby;
        static AppearancePublisher publisher;
        static RoomPackages packages;
        static int uploadKiBpsFallback = 1024;
        static bool shareAppearancesFallback = false;
        static bool shareConsentFallback = true;
        internal static ConfigEntry<int> UploadKiBpsEntry { get; set; }
        internal static ConfigEntry<bool> ShareAppearancesEntry { get; set; }
        internal static ConfigEntry<bool> ShareConsentConfirmedEntry { get; set; }
        internal static int UploadKiBps
        {
            get { return UploadKiBpsEntry != null ? UploadKiBpsEntry.Value : uploadKiBpsFallback; }
            set { uploadKiBpsFallback = value; }
        }
        internal static bool ShareAppearances
        {
            get { return ShareAppearancesEntry != null ? ShareAppearancesEntry.Value : shareAppearancesFallback; }
            set
            {
                if (ShareAppearancesEntry != null) ShareAppearancesEntry.Value = value;
                else shareAppearancesFallback = value;
                RequestUpdate();
            }
        }
        internal static bool ShareConsentConfirmed
        {
            get { return ShareConsentConfirmedEntry != null ? ShareConsentConfirmedEntry.Value : shareConsentFallback; }
            set
            {
                if (ShareConsentConfirmedEntry != null) ShareConsentConfirmedEntry.Value = value;
                else shareConsentFallback = value;
                RequestUpdate();
            }
        }

        internal static bool CanShareSource(string sourceHash, bool isHat)
        {
            if (!ShareConsentConfirmed || !ShareAppearances) return false;
            if (string.IsNullOrEmpty(sourceHash)) return true;
            if (isHat)
            {
                var hats = DIYChefCustomisation.diyHats;
                for (int i = 0; hats != null && i < hats.Count; i++)
                {
                    var hat = hats[i];
                    if (hat == null || hat.Downloaded || hat.Resources == null || hat.Resources.Source == null) continue;
                    if (hat.Resources.Source.Hash == sourceHash && DIYChefCustomisation.IsHatPrivate(hat.sourceName))
                        return false;
                }
                return true;
            }
            var catalog = DIYChefCustomisation.Catalog;
            if (catalog != null && catalog.Installed != null)
            {
                foreach (var chef in catalog.Installed.Values)
                {
                    if (chef == null || chef.Resources == null || chef.Resources.Source == null) continue;
                    if (chef.Resources.Source.Hash == sourceHash && DIYChefCustomisation.IsChefPrivate(chef.DirectoryKey))
                        return false;
                }
            }
            return true;
        }
        static ulong session;
        static double next, pausedUntil;
        static bool present;
        static readonly Dictionary<string, byte> confirmed = new Dictionary<string, byte>();
        static readonly Dictionary<ulong, PeerAppearance> peers = new Dictionary<ulong, PeerAppearance>();

        [HarmonyPostfix, HarmonyPatch(typeof(Transport), "Open")]
        internal static void Opened(Transport __instance, CSteamID lobbyId, bool __result)
        {
            if (!__result) return;
            End();
            transport = __instance;
            lobby = lobbyId;
            session = Math.Max(session + 1, (ulong)DateTime.UtcNow.Ticks);
            publisher = new AppearancePublisher(session);
            if (PackageStore.Enabled) packages = new RoomPackages(session, UploadKiBps, CanShareSource);
            next = pausedUntil = 0;
            present = false;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Transport), "Close")]
        static void Closed(Transport __instance)
        {
            if (transport == __instance) End();
        }

        internal static void End()
        {
            if (publisher == null) return;
            if (packages != null) packages.Close();
            packages = null;
            transport = null;
            publisher = null;
            peers.Clear();
            confirmed.Clear();
            PlayerHats.ClearRemote();
            var users = ClientUserSystem.m_Users;
            for (int i = 0; users != null && i < users.Count && i < 4; i++)
                if (users._items[i] != null && !users._items[i].IsLocal)
                    DIYChefCustomisation.userDIYChefID[i] = ChefIdentity.Official;
        }

        static string OutgoingHat(string name)
        {
            if (Array.IndexOf(AppearanceSnapshot.Native, name) >= 0) return name;
            var hat = DIYChefCustomisation.diyHats.Find(x => x.HatName == "Hat_" + name);
            if (hat == null || hat.Resources.Source == null || hat.Resources.Source.Error != null) return "";
            return hat.Resources.Source.Hash;
        }

        static AppearanceSnapshot Capture()
        {
            var snapshot = new AppearanceSnapshot();
            var users = ClientUserSystem.m_Users;
            for (int i = 0; i < users.Count && i < 4; i++)
            {
                var user = users._items[i];
                if (user == null || !user.IsLocal || user.SelectedChefAvatar >= 127) continue;
                var hats = PlayerHats.Compose(user);
                var slot = new AppearanceSlot {
                    Machine = (byte)user.Machine, Engagement = (byte)user.Engagement, Split = (byte)user.Split,
                    Official = (byte)user.SelectedChefAvatar, Chef = "",
                    SlotHat = OutgoingHat(hats.Slot), ChefHat = OutgoingHat(hats.Chef), DefaultHat = OutgoingHat(hats.Default)
                };
                int id = DIYChefCustomisation.userDIYChefID[i];
                if (id >= 0 && id < DIYChefCustomisation.diyChefs.Count)
                {
                    var source = DIYChefCustomisation.diyChefs[id].Resources.Source;
                    if (source != null && source.Error == null) slot.Chef = source.Hash;
                }
                // Never announce an unverified hash or a partially updated slot.
                if (slot.Chef == null || slot.SlotHat == null || slot.ChefHat == null || slot.DefaultHat == null) return null;
                snapshot.Slots.Add(slot);
            }
            return snapshot;
        }

        static string IncomingHat(ulong owner, string value)
        {
            if (value.Length != 44) return value;
            var hat = DIYChefCustomisation.diyHats.Find(x =>
                x.Resources.Source != null && x.Resources.Source.Hash == value);
            if (hat != null) return hat.HatName.Substring(4);
            DIYChefCustomisation.Index.Prioritize(value);
            return packages == null ? PlayerHats.Inherit : packages.Hat(owner, value);
        }

        static int LocalChef(ulong owner, string hash)
        {
            if (hash == "") return ChefIdentity.Official;
            foreach (var chef in DIYChefCustomisation.Catalog.Installed.Values)
                if (chef.Resources.Source != null && chef.Resources.Source.Hash == hash) return chef.LocalID;
            DIYChefCustomisation.Index.Prioritize(hash);
            return packages == null ? ChefIdentity.Missing : packages.Chef(owner, hash);
        }

        static ulong Member(User user)
        {
            var platform = user.PlatformID;
            if (platform != null && platform.m_steamId.m_SteamID != 0) return platform.m_steamId.m_SteamID;
            // Split guests can lack a separate platform account. Require an unambiguous machine owner.
            ulong member = 0;
            var users = ClientUserSystem.m_Users;
            for (int i = 0; i < users.Count; i++)
            {
                var other = users._items[i];
                if (other == null || other.IsLocal || other.Machine != user.Machine || other.PlatformID == null) continue;
                ulong candidate = other.PlatformID.m_steamId.m_SteamID;
                if (candidate == 0) continue;
                if (member != 0 && member != candidate) return 0;
                member = candidate;
            }
            return member;
        }

        static AppearanceSlot Lookup(User user, ulong owner)
        {
            PeerAppearance peer;
            if (owner == 0 || !peers.TryGetValue(owner, out peer) || peer.Current == null)
                return null;
            return peer.Current.Slots.Find(slot => slot.Machine == (byte)user.Machine &&
                slot.Engagement == (byte)user.Engagement && slot.Split == (byte)user.Split);
        }

        internal static int ConfirmedOfficial(User user)
        {
            byte avatar;
            return user != null && !user.IsLocal && confirmed.TryGetValue(PlayerHats.Key(user), out avatar)
                ? (int)avatar : -1;
        }

        static void Apply()
        {
            bool changed = false;
            var active = new HashSet<string>();
            var users = ClientUserSystem.m_Users;
            for (int i = 0; i < users.Count && i < 4; i++)
            {
                var user = users._items[i];
                if (user == null || user.IsLocal) continue;
                ulong owner = Member(user);
                var slot = Lookup(user, owner);
                string key = PlayerHats.Key(user);
                if (slot != null)
                {
                    active.Add(key);
                    if (ConfirmedOfficial(user) != slot.Official) changed = true;
                    confirmed[key] = slot.Official;
                }
                int id = slot == null ? ChefIdentity.Official : LocalChef(owner, slot.Chef);
                if (slot == null) PlayerHats.Remove(user);
                else PlayerHats.Receive(user, IncomingHat(owner, slot.SlotHat), IncomingHat(owner, slot.ChefHat), IncomingHat(owner, slot.DefaultHat));
                if (DIYChefCustomisation.userDIYChefID[i] == id) continue;
                DIYChefCustomisation.userDIYChefID[i] = id;
                changed = true;
            }
            foreach (string key in new List<string>(confirmed.Keys))
                if (!active.Contains(key)) { confirmed.Remove(key); PlayerHats.RemoveKey(key); changed = true; }
            if (changed && ClientUserSystem.usersChanged != null) ClientUserSystem.usersChanged();
        }

        internal static void RequestUpdate()
        {
            if (publisher != null) next = 0;
        }

        internal static void Tick()
        {
            if (publisher == null || DIYChefCustomisation.Index == null || ClientUserSystem.m_Users == null) return;
            double now = Time.realtimeSinceStartup;
            try
            {
                if (!SteamPlayerManager.Initialized) { End(); return; }
                if (now < pausedUntil) return;
                if (now < next)
                {
                    if (present && packages != null) packages.Pump(now);
                    return;
                }
                next = now + 0.25;
                ulong self = SteamUser.GetSteamID().m_SteamID;
                var members = new HashSet<ulong>();
                int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
                for (int i = 0; i < count; i++)
                    members.Add(SteamMatchmaking.GetLobbyMemberByIndex(lobby, i).m_SteamID);
                if (self == 0 || !members.Remove(self))
                {
                    if (present)
                    {
                        peers.Clear();
                        if (packages != null) packages.Close();
                        session = Math.Max(session + 1, (ulong)DateTime.UtcNow.Ticks);
                        packages = PackageStore.Enabled ? new RoomPackages(session, UploadKiBps, CanShareSource) : null;
                        publisher = new AppearancePublisher(session);
                        present = false;
                        Apply();
                    }
                    return;
                }
                present = true;

                bool editing = ChefGridMenu.Active != null || ChefGridLobby.Blocking || ChefSelectionMenu.Editing;
                string value = publisher.Update(editing ? null : Capture(), editing, now);
                if (value != null)
                {
                    SteamMatchmaking.SetLobbyMemberData(lobby, V2Key, value);
                    SteamMatchmaking.SetLobbyMemberData(lobby, V1Key, publisher.Current.Encode(AppearanceSnapshot.ProtocolV1));
                }
                foreach (ulong old in new List<ulong>(peers.Keys)) if (!members.Contains(old)) peers.Remove(old);
                foreach (ulong member in members)
                {
                    PeerAppearance peer;
                    if (!peers.TryGetValue(member, out peer)) peers.Add(member, peer = new PeerAppearance());
                    peer.Observe(SteamMatchmaking.GetLobbyMemberData(lobby, new CSteamID(member), V2Key),
                        SteamMatchmaking.GetLobbyMemberData(lobby, new CSteamID(member), V1Key));
                }
                if (packages != null)
                {
                    packages.Poll(lobby, publisher.Current, peers, now);
                    packages.Pump(now);
                }
                Apply();
            }
            catch (Exception error)
            {
                pausedUntil = next = now + 5;
                DIYChefPlugin.Warn("Steam appearance update failed: " + error.Message);
            }
        }
    }
}
