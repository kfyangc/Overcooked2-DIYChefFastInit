using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using Team17.Online;

namespace OC2DIYChef
{
    internal sealed class ChefGridEntry
    {
        internal ChefAvatarData Avatar;
        internal uint OfficialID;
        internal int CustomID = ChefIdentity.Official;
        internal string Hat;
        internal bool Locked;
        string label;
        internal string Label { get { return label ?? (label = Avatar.HeadName.Replace("Chef_", "").Replace('_', ' ')); } }
    }

    internal static class ChefGridRoster
    {
        static readonly MethodInfo sendAvatar = AccessTools.Method("ClientMessenger:ChefAvatar");
        static readonly FieldInfo selection = AccessTools.Field(typeof(FrontendChefCustomisation), "m_chefSelection");
        static readonly FieldInfo unlockedField = AccessTools.Field(typeof(FrontendChefCustomisation), "m_unlockedAvatars");

        internal static List<ChefGridEntry> Build(ChefAvatarData[] all, ChefAvatarData[] unlocked)
        {
            var result = new List<ChefGridEntry>();
            if (!DIYChefCustomisation.Enabled)
            {
                foreach (var avatar in unlocked)
                {
                    int id = Array.IndexOf(all, avatar);
                    if (id >= 0) result.Add(new ChefGridEntry { Avatar = avatar, OfficialID = (uint)id, Hat = "" });
                }
                return result;
            }
            // Keep preferred official chefs visible even when the game has not unlocked them.
            foreach (var pair in DIYChefCustomisation.preferredChefs)
            {
                var custom = DIYChefCustomisation.diyChefs.Find(x => x.HeadName == pair.Key);
                if (custom != null)
                    result.Add(new ChefGridEntry { Avatar = custom, OfficialID = DIYChefCustomisation.defaultChefID,
                        CustomID = custom.LocalID, Hat = pair.Value });
                else
                {
                    int id = Array.FindIndex(all, x => x.HeadName == pair.Key);
                    if (id >= 0) result.Add(new ChefGridEntry { Avatar = all[id], OfficialID = (uint)id,
                        Hat = pair.Value, Locked = Array.IndexOf(unlocked, all[id]) < 0 });
                }
            }
            return result;
        }

        internal static int FirstSelectable(List<ChefGridEntry> entries)
        {
            return entries.FindIndex(x => !x.Locked);
        }

        internal static int Find(List<ChefGridEntry> entries, int player)
        {
            var user = ClientUserSystem.m_Users._items[player];
            int custom = DIYChefCustomisation.userDIYChefID[player];
            return entries.FindIndex(x => !x.Locked && (custom != ChefIdentity.Official ? x.CustomID == custom :
                x.CustomID == ChefIdentity.Official && x.OfficialID == user.SelectedChefAvatar));
        }

        internal static int Find(List<ChefGridEntry> entries, ChefGridEntry previous)
        {
            return entries.FindIndex(x => !x.Locked && (previous.CustomID != ChefIdentity.Official ? x.CustomID == previous.CustomID :
                x.CustomID == ChefIdentity.Official && x.Avatar.HeadName == previous.Avatar.HeadName));
        }

        internal static List<ChefGridEntry> Refresh(List<ChefGridEntry> previous, ChefAvatarData[] all, ChefAvatarData[] unlocked)
        {
            var result = Build(all, unlocked);
            for (int i = 0; i < result.Count; i++)
            {
                var incoming = result[i];
                var existing = previous.Find(x => x.Avatar == incoming.Avatar && x.CustomID == incoming.CustomID);
                // Invalidate thumbnails when the default hat or unlock state changes.
                // Selection matching still uses the stable chef ID below.
                if (existing == null || existing.Hat != incoming.Hat || existing.Locked != incoming.Locked) continue;
                existing.OfficialID = incoming.OfficialID;
                result[i] = existing; // Preserve thumbnail/cache identity across reordering.
            }
            return result;
        }

        internal static bool Select(ChefGridEntry entry, int player, FrontendChefCustomisation view)
        {
            if (entry.Locked) return false;
            var users = ClientUserSystem.m_Users;
            if (player < 0 || player >= users.Count || player >= DIYChefCustomisation.userDIYChefID.Length ||
                !users._items[player].IsLocal || !view.IsActive()) return false;
            var all = GameUtils.GetAvatarDirectoryData().Avatars;
            if (entry.OfficialID >= all.Length) return false;
            var user = users._items[player];
            // Install custom ID first: sending the official avatar can refresh the lobby immediately.
            DIYChefCustomisation.userDIYChefID[player] = entry.CustomID;
            // Update the user only at an explicit selection, as the native action
            // does. ChefAvatar sends a message; view data is an isolated copy.
            user.SelectedChefAvatar = entry.OfficialID;
            var data = view.GetCurrentSelection();
            if (data != null) data.Character = all[entry.OfficialID];
            selection.SetValue(view, Array.IndexOf((ChefAvatarData[])unlockedField.GetValue(view), all[entry.OfficialID]));
            sendAvatar.Invoke(null, new object[] { entry.OfficialID, user });
            if (DIYChefCustomisation.Enabled && DIYChefCustomisation.localClient != null)
            {
                PlayerHatNetwork.Send(user);
            }
            if (ClientUserSystem.usersChanged != null) ClientUserSystem.usersChanged();
            return true;
        }
    }
}
