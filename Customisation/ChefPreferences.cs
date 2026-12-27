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
        static HashSet<string> privateChefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static HashSet<string> privateHats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal static int PreferenceRevision { get; private set; }
        internal static Action OnPrivacyChanged { get; set; }

        internal static bool IsChefPrivate(string directoryKey)
        {
            return !string.IsNullOrEmpty(directoryKey) && privateChefs.Contains(directoryKey);
        }

        internal static bool IsHatPrivate(string hatName)
        {
            string key = ChefPreferenceDocument.NormalizeHatKey(hatName);
            return !ChefPreferenceDocument.IsNativeHat(key) && privateHats.Contains(key);
        }

        internal static bool IsCustomHatName(string hatName)
        {
            return !ChefPreferenceDocument.IsNativeHat(hatName);
        }

        internal static bool ToggleChefPrivate(string directoryKey)
        {
            if (string.IsNullOrEmpty(directoryKey)) return false;
            bool next = !IsChefPrivate(directoryKey);
            if (preferenceFile == null) return false;
            try
            {
                ChefPreferenceDocument document;
                bool written = preferenceFile.TryUpdateChefPrivate(directoryKey, next, out document);
                if (document != null)
                {
                    privateChefs = document.PrivateChefs;
                    privateHats = document.PrivateHats;
                }
                if (written)
                {
                    DIYChefPlugin.Log("Updated chef privacy in prefer.txt: " + directoryKey + " -> " + (next ? "PRIVATE" : "PUBLIC"));
                    if (OnPrivacyChanged != null) OnPrivacyChanged();
                }
                return written;
            }
            catch (Exception error)
            {
                DIYChefPlugin.Warn("Failed to update chef privacy in prefer.txt: " + error.Message);
                return false;
            }
        }

        internal static bool ToggleHatPrivate(string hatName)
        {
            string key = ChefPreferenceDocument.NormalizeHatKey(hatName);
            if (ChefPreferenceDocument.IsNativeHat(key) || preferenceFile == null) return false;
            bool next = !IsHatPrivate(key);
            try
            {
                ChefPreferenceDocument document;
                bool written = preferenceFile.TryUpdateHatPrivate(key, next, out document);
                if (document != null)
                {
                    privateChefs = document.PrivateChefs;
                    privateHats = document.PrivateHats;
                }
                if (written)
                {
                    DIYChefPlugin.Log("Updated hat privacy in prefer.txt: " + key + " -> " + (next ? "PRIVATE" : "PUBLIC"));
                    if (OnPrivacyChanged != null) OnPrivacyChanged();
                }
                return written;
            }
            catch (Exception error)
            {
                DIYChefPlugin.Warn("Failed to update hat privacy in prefer.txt: " + error.Message);
                return false;
            }
        }

        static void LoadPreferredChefs()
        {
            preferenceFile = new ChefPreferenceFile(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location));
            preferredChefs = new KeyValuePair<string, string>[0];
            enableLobbySwitchChef = false;
            privateChefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            privateHats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                ChefPreferenceDocument document;
                if (preferenceFile.TryRead(Time.realtimeSinceStartup, out document))
                {
                    preferredChefs = document.Chefs;
                    enableLobbySwitchChef = document.LobbySwitch;
                    privateChefs = document.PrivateChefs;
                    privateHats = document.PrivateHats;
                }
            }
            catch (IOException error) { DIYChefPlugin.Warn("prefer.txt read will retry: " + error.Message); }
        }

        internal static ChefPreferenceFile Preferences { get { return preferenceFile; } }

        internal static void UpdatePreferences()
        {
            if (!registered || preferenceFile == null) return;
            var progress = GameUtils.GetMetaGameProgress();
            if (progress == null) return;
            var previous = preferredChefs;
            bool previousLobby = enableLobbySwitchChef;
            var previousPrivateChefs = privateChefs;
            var previousPrivateHats = privateHats;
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
                privateChefs = document.PrivateChefs;
                privateHats = document.PrivateHats;
                var hats = LoadAllDIYHat(true);
                while (hats.MoveNext()) { }
                LoadAllDIYChef(progress);
                ConfigureChefDefaults(progress, document.Chefs.Length != 0);
            }
            catch (Exception error)
            {
                preferredChefs = previous; enableLobbySwitchChef = previousLobby;
                privateChefs = previousPrivateChefs; privateHats = previousPrivateHats;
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
            if (OnPrivacyChanged != null) OnPrivacyChanged();
            DIYChefPlugin.Log("Reloaded prefer.txt entries=" + preferredChefs.Length +
                " privateChefs=" + privateChefs.Count + " privateHats=" + privateHats.Count);
        }
    }
}
