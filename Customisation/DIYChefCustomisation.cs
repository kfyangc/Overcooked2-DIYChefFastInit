using HarmonyLib;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Team17.Online;
using Team17.Online.Multiplayer;
using Team17.Online.Multiplayer.Messaging;
using BitStream;
using OC2DIYChef.Extension;
using System.Collections;

namespace OC2DIYChef
{
    public static partial class DIYChefCustomisation
    {
        public static KeyValuePair<string, string>[] preferredChefs;
        public static uint defaultChefID = 127;
        public static List<DIYChefAvatarData> diyChefs = new List<DIYChefAvatarData>();
        public static List<HatData> diyHats = new List<HatData>();
        public static int[] userDIYChefID = Enumerable.Repeat(ChefIdentity.Official, 4).ToArray();
        public static bool enableLobbySwitchChef = false;
        public static ChefAvatarData defaultTemplate;

        public static Client localClient = null;
        public const MessageType diyChefMessageType = (MessageType)67;

        static bool registered, subscribed;
        static readonly HashSet<Mesh> fixedMeshes = new HashSet<Mesh>();

        public static void OnAwake(MetaGameProgress metaGameProgress)
        {
            if (registered) return;
            var timer = System.Diagnostics.Stopwatch.StartNew();
            defaultTemplate = metaGameProgress.AvatarDirectory.Avatars[15];
            LoadPreferredChefs();
            bool hasPreferences = preferredChefs.Length != 0;
            var hats = LoadAllDIYHat();
            while (hats.MoveNext()) { }
            LoadAllDIYChef(metaGameProgress);
            ConfigureChefDefaults(metaGameProgress, hasPreferences);
            // OnStartup warms the actual roll in RandomChef.ApplyChoice.
            if (RandomChef.Mode != RandomChefMode.OnStartup)
                ChefLoading.WarmDefault(diyChefs.Find(chef => chef.LocalID == initialDIYChefID));
            registered = true;
            IndexInstalled();
            DIYChefPlugin.Log("Register chefs=" + diyChefs.Count + " hats=" + diyHats.Count +
                " elapsedMs=" + timer.Elapsed.TotalMilliseconds.ToString("F2") + " (metadata only)");
            if (subscribed) return;
            subscribed = true;
            ServerUserSystem.OnUserRemovedWithIndex = (GenericVoid<User, int>)Delegate.Combine(ServerUserSystem.OnUserRemovedWithIndex, new GenericVoid<User, int>(OnUserRemoved));
            ServerUserSystem.OnUserAdded = (GenericVoid<User>)Delegate.Combine(ServerUserSystem.OnUserAdded, new GenericVoid<User>(OnUserAdded));
        }

        public static void Shutdown()
        {
            ChefUiCache.Reset();
            if (Index != null) Index.Stop();
            if (!subscribed) return;
            ServerUserSystem.OnUserRemovedWithIndex -= OnUserRemoved;
            ServerUserSystem.OnUserAdded -= OnUserAdded;
            subscribed = false;
        }

        static void RegisterHat(string name)
        {
            if (diyHats.Any(x => x.HatName == "Hat_" + name)) return;
            var hat = HatData.Create(name);
            if (hat != null) diyHats.Add(hat);
        }

        static IEnumerator LoadAllDIYHat(bool refresh = false)
        {
            if (!refresh) diyHats.Clear();
            RegisterHat("Santa");
            RegisterHat("Baseballcap");

            string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string path = dir + "/Resources/HATS";
            if (!Directory.Exists(path))
                yield break;

            DirectoryInfo parent = new DirectoryInfo(path);
            foreach (DirectoryInfo folder in parent.GetDirectories())
            {
                string name = folder.Name;
                if (name == "Santa" || name == "Baseballcap") continue;
                if (File.Exists($"{path}/{name}/t_{name}.png") &&
                    File.Exists($"{path}/{name}/m_{name}.txt"))
                {
                    RegisterHat(name);
                }
            }
            yield break;
        }

        static void FixBodyMeshBug(MetaGameProgress metaGameProgress)
        {
            var avatar = metaGameProgress.AvatarDirectory.Avatars[15];
            foreach (var prefab in new GameObject[] { avatar.FrontendModelPrefab, avatar.ModelPrefab, avatar.UIModelPrefab })
            {
                Mesh mesh = prefab.transform.Find("Mesh/Body").GetComponent<SkinnedMeshRenderer>().sharedMesh;
                if (!fixedMeshes.Add(mesh)) continue;
                BoneWeight[] boneWeights = mesh.boneWeights;
                if (boneWeights.Length <= 256) continue;
                boneWeights[166] = boneWeights[255];
                boneWeights[256] = boneWeights[255];
                mesh.boneWeights = boneWeights;
            }
        }

        internal static SourceIndex Index { get; private set; }

        static void IndexInstalled()
        {
            if (Index != null) Index.Stop();
            var sources = new List<AppearanceSource>();
            foreach (var chef in Catalog.Installed.Values)
            {
                var source = new AppearanceSource(chef.Resources.Path, chef.template.HeadName, null, DIYChefAvatarData.AllowsPart);
                chef.Resources.Source = source;
                if (chef.LocalID == initialDIYChefID || Array.IndexOf(userDIYChefID, chef.LocalID) >= 0) sources.Insert(0, source);
                else sources.Add(source);
            }
            foreach (var hat in diyHats)
            {
                if (hat.Downloaded || hat.sourceName == "Santa" || hat.sourceName == "Baseballcap") continue;
                var source = new AppearanceSource(hat.Resources.Path, null, hat.sourceName, null);
                hat.Resources.Source = source;
                sources.Insert(0, source);
            }
            Index = new SourceIndex(sources, AssetDiskCache.Root);
            Index.Start();
            var selected = new HashSet<string>(preferredChefs.Select(pair => pair.Key));
            ChefUiCache.Schedule(Catalog.Installed.Values.Where(chef => selected.Contains(chef.HeadName)));
        }

        internal static ChefCatalog Catalog { get; private set; }

        static void LoadAllDIYChef(MetaGameProgress progress)
        {
            string root = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "Resources");
            var catalog = new ChefCatalog(root, progress.AvatarDirectory.Avatars.Select(x => x.HeadName),
                diyChefs, DIYChefAvatarData.Create, DIYChefPlugin.Warn, registered);
            if (catalog.Installed.Count != 0) FixBodyMeshBug(progress);
            var warnings = new List<string>();
            preferredChefs = catalog.Resolve(preferredChefs, hat =>
                HatData.originalHats.Contains(hat) || diyHats.Any(x => !x.Downloaded && x.HatName == "Hat_" + hat), warnings.Add);
            if (warnings.Count != 0) ShowWarningDialog(string.Join("\n", warnings.ToArray()));
            Catalog = catalog;
        }

        public static void SwitchChef(int player, int step, out uint uAvatarID, out int uDIYAvatarID)
        {
            FastList<User> users = ClientUserSystem.m_Users;
            MetaGameProgress metaGameProgress = GameUtils.GetMetaGameProgress();
            var unlockedAvatars = metaGameProgress.GetUnlockedAvatars();
            var allAvatars = GameUtils.GetAvatarDirectoryData().Avatars;

            int id = (int)users._items[player].SelectedChefAvatar;
            int id1 = userDIYChefID[player];
            string headName = (diyChefs.Find(x => x.LocalID == id1)?.HeadName) ?? allAvatars[id].HeadName;
            int newIndex = preferredChefs.FindIndex_Predicate(x => x.Key == headName);
            uAvatarID = defaultChefID;
            uDIYAvatarID = ChefIdentity.Official;
            for (int attempts = 0; attempts < preferredChefs.Length; attempts++)
            {
                newIndex = MathUtils.Wrap(newIndex + step, 0, preferredChefs.Length);
                if (unlockedAvatars.Any(x => x.HeadName == preferredChefs[newIndex].Key))
                    break;
                if (diyChefs.Any(x => x.HeadName == preferredChefs[newIndex].Key))
                    break;
            }

            int avatarID = allAvatars.FindIndex_Predicate(x => x.HeadName == preferredChefs[newIndex].Key);
            uAvatarID = avatarID < 0 ? defaultChefID : (uint)avatarID;
            var diyAvatar = diyChefs.Find(x => x.HeadName == preferredChefs[newIndex].Key);
            uDIYAvatarID = diyAvatar == null ? ChefIdentity.Official : diyAvatar.LocalID;
        }

        private static void ShowWarningDialog(string message)
        {
            T17DialogBox dialog = T17DialogBoxManager.GetDialog(false);
            if (dialog != null)
            {
                dialog.Initialize("Text.Warning", $"\"{message}\"", "Text.Button.Continue",
                    string.Empty, string.Empty, T17DialogBox.Symbols.Warning, true, true, false);
                dialog.Show();
            }
        }

        public static bool Enabled
        {
            get { return defaultChefID != 127U; }
        }

        internal static bool Registered
        {
            get { return registered; }
        }

        public static void SetHideFlagsRecursive(GameObject gameObject, HideFlags hideFlags)
        {
            gameObject.hideFlags = hideFlags;
            foreach (Transform child in gameObject.transform)
                SetHideFlagsRecursive(child.gameObject, hideFlags);
        }
    }
}
