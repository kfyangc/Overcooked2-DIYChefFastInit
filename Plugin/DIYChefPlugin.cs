using BepInEx;
using HarmonyLib;
using System.Collections;

namespace OC2DIYChef
{
    [BepInPlugin("dev.gua.overcooked.diychef", "DIYChef 厨房暖暖 快速载入 / DIYChef 厨房暖暖 启动速度优化 / DIYChef FastInit", PluginVersion.Value)]
    [BepInProcess("Overcooked2.exe")]
    public class DIYChefPlugin : BaseUnityPlugin
    {
        static DIYChefPlugin pluginInstance;
        static Harmony patcher;

        public void Awake()
        {
            pluginInstance = this;
            SteamAppearance.UploadKiBps = Config.Bind("Network", "MaxUploadKiBps", 1024,
                "Shared appearance upload limit in KiB/s (32-8192).").Value;
            ChefLoading.Configure(Config);
            ChefGridMenu.Configure(Config);
            PlayerHats.Configure(Config);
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
            ModelTestCompatibility.Initialize();
        }

        void Update()
        {
            DIYChefCustomisation.UpdatePreferences();
            SteamAppearance.Tick();
            ChefLoading.Update();
            PlayerHats.Update();
        }

        void LateUpdate()
        {
            ChefGridFrontendUpdate.Tick();
            FrontendCancelTrace.Observe();
            ChefGridLobby.UpdateFrame();
            ChefGridPlayerMenu.UpdateFrame();
            ModelTestCompatibility.LateUpdate();
            if (ChefGridMenu.Active != null) ChefGridMenu.Active.RenderPreviews();
        }

        void OnDestroy()
        {
            ChefGridLobby.ShutdownActive();
            if (ChefGridMenu.Active != null) ChefGridMenu.Active.CloseGrid();
            ChefGridTheme.Shutdown();
            ChefGridEngagementGuard.Shutdown();
            ChefGridPortraitCache.Shutdown();
            ModelTestCompatibility.Shutdown();
            SteamAppearance.End();
            ChefLoading.Shutdown();
            PlayerHats.Shutdown();
        }

        public static void Log(string msg) { pluginInstance.Logger.LogInfo(msg); }
        internal static void Warn(string msg) { pluginInstance.Logger.LogWarning(msg); }
    }
}
