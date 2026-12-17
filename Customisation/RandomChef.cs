using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using Team17.Online;

namespace OC2DIYChef
{
    internal static class RandomChef
    {
        internal struct PoolEntry
        {
            internal uint OfficialID;
            internal int CustomID;
            internal string HeadName;
        }

        static readonly MethodInfo selectChefAvatar = AccessTools.Method("ClientMessenger:ChefAvatar");
        static readonly System.Random rng = new System.Random();
        static RandomChefMode modeFallback = RandomChefMode.Off;
        static int lastRolledLoaderId;

        internal static ConfigEntry<RandomChefMode> ModeEntry { get; set; }

        internal static RandomChefMode Mode
        {
            get { return ModeEntry != null ? ModeEntry.Value : modeFallback; }
            set
            {
                if (ModeEntry != null) ModeEntry.Value = value;
                else modeFallback = value;
            }
        }

        internal static RandomChefMode CycleMode()
        {
            RandomChefMode next;
            switch (Mode)
            {
                case RandomChefMode.Off: next = RandomChefMode.OnStartup; break;
                case RandomChefMode.OnStartup: next = RandomChefMode.PerLevel; break;
                default: next = RandomChefMode.Off; break;
            }
            Mode = next;
            return next;
        }

        internal static int NextInt(int maxExclusive)
        {
            return maxExclusive <= 1 ? 0 : rng.Next(maxExclusive);
        }

        internal static List<PoolEntry> BuildPool(MetaGameProgress progress)
        {
            var result = new List<PoolEntry>();
            if (progress == null || progress.AvatarDirectory == null) return result;
            var all = progress.AvatarDirectory.Avatars;
            var unlocked = progress.GetUnlockedAvatars();
            if (all == null || unlocked == null) return result;

            if (!DIYChefCustomisation.Enabled)
            {
                for (int i = 0; i < unlocked.Length; i++)
                {
                    int id = Array.IndexOf(all, unlocked[i]);
                    if (id >= 0)
                    {
                        result.Add(new PoolEntry
                        {
                            OfficialID = (uint)id,
                            CustomID = ChefIdentity.Official,
                            HeadName = all[id].HeadName
                        });
                    }
                }
                return result;
            }

            foreach (var pair in DIYChefCustomisation.preferredChefs)
            {
                var custom = DIYChefCustomisation.diyChefs.Find(x => x.HeadName == pair.Key);
                if (custom != null)
                {
                    result.Add(new PoolEntry
                    {
                        OfficialID = DIYChefCustomisation.defaultChefID,
                        CustomID = custom.LocalID,
                        HeadName = custom.HeadName
                    });
                }
                else
                {
                    int id = Array.FindIndex(all, x => x.HeadName == pair.Key && unlocked.Contains(x));
                    if (id >= 0)
                    {
                        result.Add(new PoolEntry
                        {
                            OfficialID = (uint)id,
                            CustomID = ChefIdentity.Official,
                            HeadName = all[id].HeadName
                        });
                    }
                }
            }
            return result;
        }

        static int FindInPool(List<PoolEntry> pool, User user, int playerIndex)
        {
            int customId = playerIndex >= 0 && playerIndex < DIYChefCustomisation.userDIYChefID.Length
                ? DIYChefCustomisation.userDIYChefID[playerIndex]
                : ChefIdentity.Official;
            if (customId != ChefIdentity.Official)
                return pool.FindIndex(x => x.CustomID == customId);
            if (user == null || user.SelectedChefAvatar >= 127U) return -1;
            return pool.FindIndex(x => x.CustomID == ChefIdentity.Official && x.OfficialID == user.SelectedChefAvatar);
        }

        static void ApplyChoice(User user, int playerIndex, PoolEntry choice)
        {
            if (playerIndex < 0 || playerIndex >= DIYChefCustomisation.userDIYChefID.Length || user == null) return;
            DIYChefCustomisation.userDIYChefID[playerIndex] = choice.CustomID;
            user.SelectedChefAvatar = choice.OfficialID;
            if (selectChefAvatar != null) selectChefAvatar.Invoke(null, new object[] { choice.OfficialID, user });
            PlayerHatNetwork.Send(user);
            if (choice.CustomID != ChefIdentity.Official)
            {
                var diy = DIYChefCustomisation.diyChefs.Find(x => x.LocalID == choice.CustomID);
                if (diy != null) ChefLoading.WarmDefault(diy);
            }
        }

        // Called from NetworkUtils.SelectRandomAvatar prefix when Mode == OnStartup.
        // Returns true if handled (suppresses original avatar selection).
        internal static bool TryApplyStartupRandom()
        {
            if (Mode != RandomChefMode.OnStartup) return false;
            var progress = GameUtils.GetMetaGameProgress();
            var users = ClientUserSystem.m_Users;
            if (progress == null || users == null) return false;
            var pool = BuildPool(progress);
            if (pool.Count == 0) return false;

            var taken = new HashSet<int>();
            for (int i = 0; i < users.Count && i < 4; i++)
            {
                var u = users._items[i];
                if (u == null || !u.IsLocal || u.SelectedChefAvatar == 127U) continue;
                int existing = FindInPool(pool, u, i);
                if (existing >= 0) taken.Add(existing);
            }

            int rolled = 0;
            for (int i = 0; i < users.Count && i < 4; i++)
            {
                var u = users._items[i];
                if (u == null || !u.IsLocal || u.SelectedChefAvatar != 127U) continue;
                int pick = RandomChefPicker.PickIndex(pool.Count, -1, taken, NextInt);
                if (pick < 0) continue;
                taken.Add(pick);
                ApplyChoice(u, i, pool[pick]);
                rolled++;
            }

            if (rolled > 0)
            {
                SteamAppearance.RequestUpdate();
                DIYChefPlugin.Log("RandomChef (OnStartup) assigned " + rolled + " local player(s) from pool=" + pool.Count);
            }
            return true;
        }

        // Called when entering a kitchen level (including Restart) if Mode == PerLevel.
        internal static void OnEnterKitchen(ClientKitchenLoader loader)
        {
            if (Mode != RandomChefMode.PerLevel || loader == null) return;
            int id = loader.GetInstanceID();
            if (id == lastRolledLoaderId) return;

            var progress = GameUtils.GetMetaGameProgress();
            var users = ClientUserSystem.m_Users;
            if (progress == null || users == null || users.Count == 0) return;

            var pool = BuildPool(progress);
            if (pool.Count == 0) return;

            // Mark this loader instance rolled once we have valid users and pool.
            lastRolledLoaderId = id;

            var taken = new HashSet<int>();
            int rolled = 0;
            for (int i = 0; i < users.Count && i < 4; i++)
            {
                var u = users._items[i];
                if (u == null || !u.IsLocal) continue;
                int current = FindInPool(pool, u, i);
                int pick = RandomChefPicker.PickIndex(pool.Count, current, taken, NextInt);
                if (pick < 0) continue;
                taken.Add(pick);
                ApplyChoice(u, i, pool[pick]);
                rolled++;
            }

            if (rolled > 0)
            {
                SteamAppearance.RequestUpdate();
                if (ClientUserSystem.usersChanged != null) ClientUserSystem.usersChanged();
                DIYChefPlugin.Log("RandomChef (PerLevel) rolled " + rolled + " local player(s) from pool=" + pool.Count);
            }
        }
    }
}
