using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace OC2DIYChef
{
    public static partial class DIYChefCustomisation
    {
        static ChefPreferenceFile preferenceFile;
        internal static int PreferenceRevision { get; private set; }

        static void LoadPreferredChefs()
        {
            preferenceFile = new ChefPreferenceFile(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location));
            preferredChefs = new KeyValuePair<string, string>[0];
            enableLobbySwitchChef = false;
            try
            {
                ChefPreferenceDocument document;
                if (preferenceFile.TryRead(Time.realtimeSinceStartup, out document))
                {
                    preferredChefs = document.Chefs;
                    enableLobbySwitchChef = document.LobbySwitch;
                }
            }
            catch (IOException error) { DIYChefPlugin.Warn("prefer.txt read will retry: " + error.Message); }
        }

        internal static void UpdatePreferences()
        {
            if (!registered || preferenceFile == null) return;
            var progress = GameUtils.GetMetaGameProgress();
            if (progress == null) return;
            var previous = preferredChefs;
            bool previousLobby = enableLobbySwitchChef;
            uint previousDefault = defaultChefID, previousInitial = initialChefID;
            int previousDIY = initialDIYChefID;
            string previousHead = defaultChefHead;
            var previousCatalog = Catalog;
            int chefs = diyChefs.Count, hatsCount = diyHats.Count, caches = ResourceCache.All.Count;
            try
            {
                ChefPreferenceDocument document;
                if (!preferenceFile.TryRead(Time.realtimeSinceStartup, out document)) return;
                preferredChefs = document.Chefs;
                enableLobbySwitchChef = document.LobbySwitch;
                var hats = LoadAllDIYHat(true);
                while (hats.MoveNext()) { }
                LoadAllDIYChef(progress);
                ConfigureChefDefaults(progress, document.Chefs.Length != 0);
            }
            catch (Exception error)
            {
                preferredChefs = previous; enableLobbySwitchChef = previousLobby;
                defaultChefID = previousDefault; initialChefID = previousInitial; initialDIYChefID = previousDIY;
                defaultChefHead = previousHead;
                Catalog = previousCatalog;
                for (int i = chefs; i < diyChefs.Count; i++) UnityEngine.Object.Destroy(diyChefs[i]);
                for (int i = hatsCount; i < diyHats.Count; i++) UnityEngine.Object.Destroy(diyHats[i]);
                diyChefs.RemoveRange(chefs, diyChefs.Count - chefs);
                diyHats.RemoveRange(hatsCount, diyHats.Count - hatsCount);
                ResourceCache.All.RemoveRange(caches, ResourceCache.All.Count - caches);
                preferenceFile.RetryNextCheck();
                DIYChefPlugin.Warn("prefer.txt refresh kept the previous configuration: " + error.Message);
                return;
            }
            PreferenceRevision++;
            IndexInstalled();
            PlayerHatNetwork.Refresh();
            DIYChefPlugin.Log("Reloaded prefer.txt entries=" + preferredChefs.Length);
        }
    }
}
