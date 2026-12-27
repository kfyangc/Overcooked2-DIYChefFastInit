using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using System.Collections;
using System.IO;

namespace OC2DIYChef
{
    [BepInPlugin(ConfigSettings.PluginGuid, "DIYChef 厨房暖暖 快速载入 / DIYChef 厨房暖暖 启动速度优化 / DIYChef FastInit", PluginVersion.Value)]
    [BepInProcess("Overcooked2.exe")]
    public class DIYChefPlugin : BaseUnityPlugin
    {
        static DIYChefPlugin pluginInstance;
        internal static DIYChefPlugin Instance { get { return pluginInstance; } }
        static Harmony patcher;
        ConfigSettings configSettings;
        LegacyChefMigrationDialog migration;

        public void Awake()
        {
            pluginInstance = this;
            configSettings = new ConfigSettings(Warn);
            SteamAppearance.ShareAppearancesEntry = configSettings.Bind(
                Config,
                "Network",
                "ShareAppearances",
                false,
                null,
                TextKey.ConfigGroupNetwork,
                TextKey.ConfigShareAppearancesName,
                TextKey.ConfigShareAppearancesDesc,
                20);
            SteamAppearance.ShareConsentConfirmedEntry = Config.Bind(
                "Network",
                "ShareConsentConfirmed",
                false,
                new ConfigDescription(
                    "Internal flag recording whether the first-run appearance sharing agreement has been acknowledged.",
                    null,
                    ConfigSettings.HiddenTag));
            SteamAppearance.ShareAppearancesEntry.SettingChanged += (sender, args) => SteamAppearance.RequestUpdate();
            SteamAppearance.ShareConsentConfirmedEntry.SettingChanged += (sender, args) => SteamAppearance.RequestUpdate();
            DIYChefCustomisation.OnPrivacyChanged = SteamAppearance.RequestUpdate;
            SteamAppearance.UploadKiBpsEntry = configSettings.Bind(
                Config,
                "Network",
                "MaxUploadKiBps",
                1024,
                new AcceptableValueRange<int>(32, 8192),
                TextKey.ConfigGroupNetwork,
                TextKey.ConfigMaxUploadKiBpsName,
                TextKey.ConfigMaxUploadKiBpsDesc,
                10);
            ChefLoading.Configure(Config);
            ChefGridMenu.Configure(Config, configSettings);
            RandomChef.ModeEntry = configSettings.Bind(
                Config,
                "ChefSelection",
                "RandomChefMode",
                RandomChefMode.Off,
                null,
                TextKey.ConfigGroupChefSelection,
                TextKey.ConfigRandomChefName,
                TextKey.ConfigRandomChefDesc,
                10,
                ConfigSettings.FormatRandomChefMode,
                ConfigSettings.ParseRandomChefMode);
            PlayerHats.Configure(Config, ConfigSettings.HiddenTag);
            configSettings.TryConnectModSettings();
            Log("Version " + PluginVersion.Value + "; " + typeof(DIYChefPlugin).Assembly.Location);
            patcher = new Harmony("dev.gua.overcooked.diychef");
            patcher.PatchAll(typeof(Patch));
            patcher.PatchAll(typeof(Patch.FrontendChefCustomisationPatch));
            patcher.PatchAll(typeof(ChefGridPatches));
            patcher.PatchAll(typeof(FrontendCancelTrace));
            patcher.PatchAll(typeof(ChefGridFrontendUpdate));
            patcher.PatchAll(typeof(ChefGridLobbyPatches));
            patcher.PatchAll(typeof(ChefGridPlayerMenu));
            patcher.PatchAll(typeof(ChefGridWorldMap));
            OnlinePatch.Patch(patcher);
            patcher.PatchAll(typeof(SteamAppearance));
            Patch.PatchInternal(patcher);
            foreach (var patched in patcher.GetPatchedMethods())
                Log("Patched: " + patched.FullDescription());
        }

        void Start()
        {
            if (configSettings != null)
            {
                configSettings.TryConnectModSettings();
                configSettings.SyncLanguage();
            }
            ModelTestCompatibility.Initialize();
            string plugins = Paths.PluginPath;
            string directory = Path.GetDirectoryName(typeof(DIYChefPlugin).Assembly.Location);
            migration = new LegacyChefMigrationDialog(
                () => LegacyChefMigration.FindAll(plugins, directory, LegacyChefIdentity.IsLegacyPlugin, Warn),
                () => DIYChefCustomisation.Preferences.RefreshNow());
        }

        void Update()
        {
            if (configSettings != null) configSettings.SyncIfLanguageChanged();
            if (migration != null && !migration.Tick()) migration = null;
            if (migration == null || !migration.Importing) DIYChefCustomisation.UpdatePreferences();
            if (migration == null || ShareConsentDialog.IsOpen) ShareConsentDialog.Tick();
            SteamAppearance.Tick();
            ChefUiCache.Tick(ChefLoading.Idle);
            ChefLoading.Update();
            PlayerHats.Update();
            AppearanceNoticeView.Tick();
        }

        void LateUpdate()
        {
            ChefGridFrontendGuard.UpdateFrame();
            ChefGridFrontendUpdate.Tick();
            FrontendCancelTrace.Observe();
            ChefGridLobby.UpdateFrame();
            ChefGridPlayerMenu.UpdateFrame();
            ModelTestCompatibility.LateUpdate();
            if (ChefGridMenu.Active != null) ChefGridMenu.Active.RenderPreviews();
        }

        void OnDestroy()
        {
            AppearanceNoticeView.Close();
            if (migration != null) migration.Shutdown();
            ShareConsentDialog.Shutdown();
            ChefGridLobby.ShutdownActive();
            if (ChefGridMenu.Active != null) ChefGridMenu.Active.CloseGrid();
            ChefGridFrontendGuard.Shutdown();
            ChefGridTheme.Shutdown();
            ChefGridEngagementGuard.Shutdown();
            ChefGridPortraitCache.Shutdown();
            ModelTestCompatibility.Shutdown();
            SteamAppearance.End();
            ChefLoading.Shutdown();
            PlayerHats.Shutdown();
            if (configSettings != null)
            {
                configSettings.Dispose();
                configSettings = null;
            }
        }

        public static void Log(string msg) { pluginInstance.Logger.LogInfo(msg); }
        internal static void Warn(string msg) { pluginInstance.Logger.LogWarning(msg); }
    }
}
