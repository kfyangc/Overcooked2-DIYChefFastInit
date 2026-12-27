using System;
using System.Collections.Generic;
using System.Globalization;

namespace OC2DIYChef
{
    /// <summary>Stable keys for every player-visible localized string.</summary>
    internal enum TextKey
    {
        // Warning dialogs
        DialogDefaultInvalid,
        DialogMissingInfo,
        DialogMissingTexture,
        DialogNameConflict,
        DialogHatInvalid,
        ShareDecodedLimit,
        ShareTransferLimit,
        ShareProtocolV1Limit,
        MigrationTitle, MigrationPrompt, MigrationAccept, MigrationNext, MigrationLater,
        MigrationProgress, MigrationDone, MigrationFailed,

        // Chef grid overlay
        GridTitle,
        GridBack,
        EditList, EditActive, EditInactive, EditFirst, EditLobby, EditReload, EditError, EditChanged, EditSaved, EditKeep,
        EditPreview, EditHover, EditDefault, EditEnable, EditDisable, EditEarlier, EditLater,
        EditDrag,
        EditInactiveHint, EditReadError, EditApplyError,
        GridPlayerReady,
        GridPlayerSelecting,
        GridLocked,
        GridNoAvailableChefs,
        GridPreviewFailed,
        GridPreviewLoading,
        GridKindOriginal,
        GridKindCustom,
        GridHatDefault,
        GridHatNone,
        GridHatFancy,
        GridHatSanta,
        GridHatBaseballcap,
        GridHintCycleHat,
        GridAcceptUnavailable,
        GridAcceptEdit,
        GridAcceptReady,
        GridTeamReady,
        GridShareOn,
        GridShareOff,
        GridChefPublic,
        GridChefPrivate,
        GridHintChefPublic,
        GridHintChefPrivate,
        GridHintHatPublic,
        GridHintHatPrivate,
        GridHintShareGlobalOff,
        GridHintShareInfo,
        GridRandomOff,
        GridRandomStartup,
        GridRandomPerLevel,
        GridHintRandomOff,
        GridHintRandomStartup,
        GridHintRandomPerLevel,
        GridHintRandomRoll,

        // Arcade lobby player name menu
        LobbyChangeChef,

        // Configuration UI (OC2ModSettings / ConfigurationManager)
        ConfigModName,
        ConfigGroupChefSelection,
        ConfigGroupNetwork,
        ConfigGridEnabledName,
        ConfigGridEnabledDesc,
        ConfigGridDensityName,
        ConfigGridDensityDesc,
        ConfigGridDensitySpacious,
        ConfigGridDensityCozy,
        ConfigGridDensityStandard,
        ConfigRandomChefName,
        ConfigRandomChefDesc,
        ConfigRandomChefOff,
        ConfigRandomChefStartup,
        ConfigRandomChefPerLevel,
        ConfigShareAppearancesName,
        ConfigShareAppearancesDesc,
        ConfigMaxUploadKiBpsName,
        ConfigMaxUploadKiBpsDesc,

        // First-run appearance sharing consent & guide dialog
        ConsentTitle,
        ConsentTermsHeading,
        ConsentTermsBody,
        ConsentGuideHeading,
        ConsentGuideBody,
        ConsentToggleTitle,
        ConsentToggleDescOff,
        ConsentToggleDescOn,
        ConsentConfirmOff,
        ConsentConfirmOn,

        Count
    }

    /// <summary>
    /// Single-file localization store covering all 12 languages supported by Overcooked! 2.
    /// Player-visible text resolves dynamically via Get/Format; diagnostic logs stay English.
    /// </summary>
    internal static class I18n
    {
        internal static readonly SupportedLanguages[] AllLanguages = new[]
        {
            SupportedLanguages.English,
            SupportedLanguages.Chinese,
            SupportedLanguages.ChineseTraditional,
            SupportedLanguages.Japanese,
            SupportedLanguages.Korean,
            SupportedLanguages.French,
            SupportedLanguages.Italian,
            SupportedLanguages.German,
            SupportedLanguages.Spanish,
            SupportedLanguages.Russian,
            SupportedLanguages.Polish,
            SupportedLanguages.Brazilian
        };

        private static readonly string[] EnglishTable = BuildEnglish();
        private static readonly Dictionary<SupportedLanguages, string[]> Tables = BuildAllTables();

        // Optional override for isolated offline tests.
        internal static SupportedLanguages? LanguageOverride { get; set; }

        internal static SupportedLanguages CurrentLanguage
        {
            get
            {
                if (LanguageOverride.HasValue) return LanguageOverride.Value;
                try { return Localization.GetLanguage(); }
                catch { return SupportedLanguages.English; }
            }
        }

        internal static string Get(TextKey key)
        {
            return Get(CurrentLanguage, key);
        }

        internal static string Get(SupportedLanguages language, TextKey key)
        {
            int index = (int)key;
            if (index < 0 || index >= (int)TextKey.Count) return string.Empty;
            string[] table;
            if (Tables.TryGetValue(language, out table))
            {
                string value = table[index];
                if (!string.IsNullOrEmpty(value)) return value;
            }
            return EnglishTable[index] ?? string.Empty;
        }

        internal static string Format(TextKey key, params object[] args)
        {
            return Format(CurrentLanguage, key, args);
        }

        internal static string Format(SupportedLanguages language, TextKey key, params object[] args)
        {
            string pattern = Get(language, key);
            if (args == null || args.Length == 0) return pattern;
            try { return string.Format(CultureInfo.InvariantCulture, pattern, args); }
            catch
            {
                try { return string.Format(CultureInfo.InvariantCulture, Get(SupportedLanguages.English, key), args); }
                catch { return pattern; }
            }
        }

        internal static string[] GetUiOsFontCandidates(SupportedLanguages language)
        {
            switch (language)
            {
                case SupportedLanguages.Chinese:
                    return new[] { "Microsoft YaHei", "SimHei", "Arial" };
                case SupportedLanguages.ChineseTraditional:
                    return new[] { "Microsoft JhengHei", "Microsoft YaHei", "PMingLiU", "Arial" };
                case SupportedLanguages.Japanese:
                    return new[] { "Meiryo", "Yu Gothic UI", "MS Gothic", "Arial" };
                case SupportedLanguages.Korean:
                    return new[] { "Malgun Gothic", "Gulim", "Arial" };
                default:
                    return new[] { "Segoe UI", "Arial", "Tahoma" };
            }
        }

        private static Dictionary<SupportedLanguages, string[]> BuildAllTables()
        {
            return new Dictionary<SupportedLanguages, string[]>
            {
                { SupportedLanguages.English, EnglishTable },
                { SupportedLanguages.Chinese, BuildChinese() },
                { SupportedLanguages.ChineseTraditional, BuildChineseTraditional() },
                { SupportedLanguages.Japanese, BuildJapanese() },
                { SupportedLanguages.Korean, BuildKorean() },
                { SupportedLanguages.French, BuildFrench() },
                { SupportedLanguages.Italian, BuildItalian() },
                { SupportedLanguages.German, BuildGerman() },
                { SupportedLanguages.Spanish, BuildSpanish() },
                { SupportedLanguages.Russian, BuildRussian() },
                { SupportedLanguages.Polish, BuildPolish() },
                { SupportedLanguages.Brazilian, BuildBrazilian() }
            };
        }

        private static string[] NewTable()
        {
            return new string[(int)TextKey.Count];
        }

        private static string[] BuildEnglish()
        {
            string[] t = NewTable();
            t[(int)TextKey.DialogDefaultInvalid] = "Invalid default chef";
            t[(int)TextKey.DialogMissingInfo] = "Missing INFO file: {0}";
            t[(int)TextKey.DialogMissingTexture] = "Missing main texture: {0}";
            t[(int)TextKey.DialogNameConflict] = "Name conflict: {0}, {1}";
            t[(int)TextKey.DialogHatInvalid] = "Invalid hat: {0}";
            t[(int)TextKey.ShareDecodedLimit] = "Cannot share {0}. Models and textures exceed {1} MiB.";
            t[(int)TextKey.ShareTransferLimit] = "Cannot share {0}. The package exceeds {1} MiB.";
            t[(int)TextKey.ShareProtocolV1Limit] = "{0} exceeds the limits for older clients. Teammates can update or install it locally.";
            t[(int)TextKey.MigrationTitle] = "Migrate chefs";
            t[(int)TextKey.MigrationPrompt] = "{0}   {1}\nMigrate chefs, hats and preferences from this folder? The old files will move to BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationAccept] = "Migrate";
            t[(int)TextKey.MigrationNext] = "Next";
            t[(int)TextKey.MigrationLater] = "Later";
            t[(int)TextKey.MigrationProgress] = "Copying your chefs and hats. Please keep the game open.";
            t[(int)TextKey.MigrationDone] = "Migration complete. The original files are in BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationFailed] = "Migration could not finish. Check your current list and file permissions before restarting the game.";

            t[(int)TextKey.GridTitle] = "CHEFS · {0}";
            t[(int)TextKey.GridBack] = "BACK P1";
            t[(int)TextKey.EditList] = "Edit list";
            t[(int)TextKey.EditActive] = "Enabled";
            t[(int)TextKey.EditInactive] = "Disabled";
            t[(int)TextKey.EditFirst] = "First";
            t[(int)TextKey.EditLobby] = "Lobby switching";
            t[(int)TextKey.EditReload] = "Reload";
            t[(int)TextKey.EditError] = "Save failed";
            t[(int)TextKey.EditChanged] = "File changed";
            t[(int)TextKey.EditSaved] = "Saved";
            t[(int)TextKey.EditKeep] = "Keep one unlocked official chef";
            t[(int)TextKey.EditPreview] = "Chef preview";
            t[(int)TextKey.EditHover] = "Click a portrait to select";
            t[(int)TextKey.EditDrag] = "Drag to reorder";
            t[(int)TextKey.EditDefault] = "Default";
            t[(int)TextKey.EditEnable] = "Enable chef";
            t[(int)TextKey.EditDisable] = "Disable chef";
            t[(int)TextKey.EditEarlier] = "Earlier";
            t[(int)TextKey.EditLater] = "Later";
            t[(int)TextKey.EditInactiveHint] = "Enable to change order and hat";
            t[(int)TextKey.EditReadError] = "Could not read file";
            t[(int)TextKey.EditApplyError] = "Saved, refresh failed";
            t[(int)TextKey.GridPlayerReady] = "P{0} READY";
            t[(int)TextKey.GridPlayerSelecting] = "P{0} SELECTING";
            t[(int)TextKey.GridLocked] = "LOCKED";
            t[(int)TextKey.GridNoAvailableChefs] = "NO AVAILABLE CHEFS";
            t[(int)TextKey.GridPreviewFailed] = "FAILED";
            t[(int)TextKey.GridPreviewLoading] = "LOADING…";
            t[(int)TextKey.GridKindOriginal] = "ORIGINAL";
            t[(int)TextKey.GridKindCustom] = "CUSTOM";
            t[(int)TextKey.GridHatDefault] = "DEFAULT HAT";
            t[(int)TextKey.GridHatNone] = "NO HAT";
            t[(int)TextKey.GridHatFancy] = "CHEF HAT";
            t[(int)TextKey.GridHatSanta] = "SANTA";
            t[(int)TextKey.GridHatBaseballcap] = "BASEBALL";
            t[(int)TextKey.GridHintCycleHat] = "Press {0} to cycle hats";
            t[(int)TextKey.GridAcceptUnavailable] = "UNAVAILABLE";
            t[(int)TextKey.GridAcceptEdit] = "EDIT";
            t[(int)TextKey.GridAcceptReady] = "READY";
            t[(int)TextKey.GridTeamReady] = "{0} / {1} READY";
            t[(int)TextKey.GridShareOn] = "SHARE: ON";
            t[(int)TextKey.GridShareOff] = "SHARE: OFF";
            t[(int)TextKey.GridChefPublic] = "CUSTOM · PUBLIC";
            t[(int)TextKey.GridChefPrivate] = "CUSTOM · PRIVATE";
            t[(int)TextKey.GridHintChefPublic] = "Public: teammates can see this chef (click to hide)";
            t[(int)TextKey.GridHintChefPrivate] = "Private: only you can see it unless they own it (click to share)";
            t[(int)TextKey.GridHintHatPublic] = "Public hat: teammates can see it (click to hide)";
            t[(int)TextKey.GridHintHatPrivate] = "Private hat: not shared with teammates (click to share)";
            t[(int)TextKey.GridHintShareGlobalOff] = "Sharing is off: teammates without the same mod see an official chef";
            t[(int)TextKey.GridHintShareInfo] = "View multiplayer custom chef sharing guide";
            t[(int)TextKey.GridRandomOff] = "RANDOM: OFF";
            t[(int)TextKey.GridRandomStartup] = "RANDOM: LAUNCH";
            t[(int)TextKey.GridRandomPerLevel] = "RANDOM: LEVEL";
            t[(int)TextKey.GridHintRandomOff] = "Random chef is off (click to switch: on launch / every level)";
            t[(int)TextKey.GridHintRandomStartup] = "Picks a random chef once on game launch (click to switch mode)";
            t[(int)TextKey.GridHintRandomPerLevel] = "Picks a random chef on every new level (click to switch mode)";
            t[(int)TextKey.GridHintRandomRoll] = "Roll a random chef right now";

            t[(int)TextKey.LobbyChangeChef] = "CHANGE CHEF";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Chef Selection";
            t[(int)TextKey.ConfigGroupNetwork] = "Network";
            t[(int)TextKey.ConfigGridEnabledName] = "Chef Grid";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Show independent horizontal player panels with scrolling chef grids. Disable to use the original carousel.";
            t[(int)TextKey.ConfigGridDensityName] = "Single-Player Grid Density";
            t[(int)TextKey.ConfigGridDensityDesc] = "Choose the single-player chef grid size. Spacious (6x4), Cozy (7x5), or Standard (9x6).";
            t[(int)TextKey.ConfigGridDensitySpacious] = "Spacious (6×4)";
            t[(int)TextKey.ConfigGridDensityCozy] = "Cozy (7×5)";
            t[(int)TextKey.ConfigGridDensityStandard] = "Standard (9×6)";
            t[(int)TextKey.ConfigRandomChefName] = "Random Chef";
            t[(int)TextKey.ConfigRandomChefDesc] = "Automatically pick a random available chef from prefer.txt (avoids duplicates in local multiplayer; keeps hats): Off, once on game launch, or every new level.";
            t[(int)TextKey.ConfigRandomChefOff] = "Off";
            t[(int)TextKey.ConfigRandomChefStartup] = "Once on Startup";
            t[(int)TextKey.ConfigRandomChefPerLevel] = "Every New Level";
            t[(int)TextKey.ConfigShareAppearancesName] = "Share Appearance Packages";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Automatically upload public DIY chef and hat packages to lobby members. Disable to stop uploading (PRIVATE items are never uploaded; peers with the same local files still see them).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Max Upload Speed (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Shared appearance upload limit in KiB/s (32-8192). Takes effect on the next room session.";
            t[(int)TextKey.ConsentTitle] = "Custom Chef Sharing";
            t[(int)TextKey.ConsentTermsHeading] = "Can teammates see my custom chefs?";
            t[(int)TextKey.ConsentTermsBody] = "When ON, teammates can see your custom chefs and hats even if they did not install them (display only, never added to their roster).\nIf a teammate already installed the same chef or hat, you will always see each other even when this is OFF. Items marked Private are never shared.";
            t[(int)TextKey.ConsentGuideHeading] = "Where to change this anytime";
            t[(int)TextKey.ConsentGuideBody] = "1. Main switch: Click Share at the top of the Chef Selection screen.\n2. Hide one chef: Pick a custom chef and click Custom · Public/Private.\n3. Hide one hat: Pick a custom hat and click the lock button on its right.";
            t[(int)TextKey.ConsentToggleTitle] = "Let teammates see my custom chefs & hats online";
            t[(int)TextKey.ConsentToggleDescOff] = "OFF: Teammates without it see an official chef (can change anytime at top of Chef Selection)";
            t[(int)TextKey.ConsentToggleDescOn] = "ON: Teammates see your public custom chefs & hats (can change anytime at top of Chef Selection)";
            t[(int)TextKey.ConsentConfirmOff] = "Confirm (Keep OFF)";
            t[(int)TextKey.ConsentConfirmOn] = "Confirm (Turn ON)";
            return t;
        }

        private static string[] BuildChinese()
        {
            string[] t = NewTable();
            t[(int)TextKey.DialogDefaultInvalid] = "默认厨师不可用";
            t[(int)TextKey.DialogMissingInfo] = "缺失 INFO 文件：{0}";
            t[(int)TextKey.DialogMissingTexture] = "缺失主贴图：{0}";
            t[(int)TextKey.DialogNameConflict] = "名称冲突：{0}、{1}";
            t[(int)TextKey.DialogHatInvalid] = "帽子不可用：{0}";
            t[(int)TextKey.ShareDecodedLimit] = "无法分享「{0}」。模型与贴图合计超过 {1} MiB。";
            t[(int)TextKey.ShareTransferLimit] = "无法分享「{0}」。联机包超过 {1} MiB。";
            t[(int)TextKey.ShareProtocolV1Limit] = "「{0}」超出旧版接收限制。旧版队友可更新插件或在本地安装同款。";
            t[(int)TextKey.MigrationTitle] = "迁移旧版厨师";
            t[(int)TextKey.MigrationPrompt] = "{0}   {1}\n要迁移这里的厨师、帽子和偏好设置吗？旧版文件将移至 BepInEx/plugin-backups。";
            t[(int)TextKey.MigrationAccept] = "迁移";
            t[(int)TextKey.MigrationNext] = "下一个";
            t[(int)TextKey.MigrationLater] = "稍后";
            t[(int)TextKey.MigrationProgress] = "正在迁移厨师和帽子，请勿关闭游戏。";
            t[(int)TextKey.MigrationDone] = "迁移完成。旧版文件已备份到 BepInEx/plugin-backups。";
            t[(int)TextKey.MigrationFailed] = "未完成迁移。请检查新版厨师列表和文件读写权限，再重启游戏。";

            t[(int)TextKey.GridTitle] = "选择厨师 · {0} 位厨师";
            t[(int)TextKey.GridBack] = "返回 P1";
            t[(int)TextKey.EditList] = "编辑列表";
            t[(int)TextKey.EditActive] = "已启用";
            t[(int)TextKey.EditInactive] = "未启用";
            t[(int)TextKey.EditFirst] = "设为首位";
            t[(int)TextKey.EditLobby] = "大厅快捷切换";
            t[(int)TextKey.EditReload] = "重新读取";
            t[(int)TextKey.EditError] = "保存失败";
            t[(int)TextKey.EditChanged] = "文件已更改";
            t[(int)TextKey.EditSaved] = "已保存";
            t[(int)TextKey.EditKeep] = "请保留一位已解锁的官方厨师";
            t[(int)TextKey.EditPreview] = "厨师预览";
            t[(int)TextKey.EditHover] = "点击头像选中厨师";
            t[(int)TextKey.EditDrag] = "拖动排序";
            t[(int)TextKey.EditDefault] = "默认厨师";
            t[(int)TextKey.EditEnable] = "启用厨师";
            t[(int)TextKey.EditDisable] = "停用厨师";
            t[(int)TextKey.EditEarlier] = "前移";
            t[(int)TextKey.EditLater] = "后移";
            t[(int)TextKey.EditInactiveHint] = "启用后可调整顺序和帽子";
            t[(int)TextKey.EditReadError] = "读取文件失败";
            t[(int)TextKey.EditApplyError] = "已保存，刷新失败";
            t[(int)TextKey.GridPlayerReady] = "P{0} 已确认";
            t[(int)TextKey.GridPlayerSelecting] = "P{0} 选择中";
            t[(int)TextKey.GridLocked] = "未解锁";
            t[(int)TextKey.GridNoAvailableChefs] = "没有可选厨师";
            t[(int)TextKey.GridPreviewFailed] = "预览失败";
            t[(int)TextKey.GridPreviewLoading] = "加载预览…";
            t[(int)TextKey.GridKindOriginal] = "官方厨师";
            t[(int)TextKey.GridKindCustom] = "额外厨师";
            t[(int)TextKey.GridHatDefault] = "默认帽子";
            t[(int)TextKey.GridHatNone] = "无帽子";
            t[(int)TextKey.GridHatFancy] = "厨师帽";
            t[(int)TextKey.GridHatSanta] = "圣诞帽";
            t[(int)TextKey.GridHatBaseballcap] = "棒球帽";
            t[(int)TextKey.GridHintCycleHat] = "按 {0} 换帽子";
            t[(int)TextKey.GridAcceptUnavailable] = "不可选择";
            t[(int)TextKey.GridAcceptEdit] = "重新选择";
            t[(int)TextKey.GridAcceptReady] = "确认";
            t[(int)TextKey.GridTeamReady] = "已确认 {0} / {1}";
            t[(int)TextKey.GridShareOn] = "联机分享：开";
            t[(int)TextKey.GridShareOff] = "联机分享：关";
            t[(int)TextKey.GridChefPublic] = "额外厨师 · 公开";
            t[(int)TextKey.GridChefPrivate] = "额外厨师 · 私有";
            t[(int)TextKey.GridHintChefPublic] = "公开：联机时队友能看到这个厨师（点击设为私有）";
            t[(int)TextKey.GridHintChefPrivate] = "私有：不会发给队友，只留给自己看（点击恢复公开）";
            t[(int)TextKey.GridHintHatPublic] = "帽子公开：联机时队友能看到这顶帽子（点击设为私有）";
            t[(int)TextKey.GridHintHatPrivate] = "帽子私有：不会发给队友，只留给自己看（点击恢复公开）";
            t[(int)TextKey.GridHintShareGlobalOff] = "联机分享已关闭：没装同款的队友会看到官方厨师";
            t[(int)TextKey.GridHintShareInfo] = "查看联机厨师显示说明与隐私设置指引";
            t[(int)TextKey.GridRandomOff] = "随机：关";
            t[(int)TextKey.GridRandomStartup] = "随机：启动";
            t[(int)TextKey.GridRandomPerLevel] = "随机：每局";
            t[(int)TextKey.GridHintRandomOff] = "随机厨师已关闭（点击切换：每次启动 / 每局进图）";
            t[(int)TextKey.GridHintRandomStartup] = "每次重开游戏随机选一个厨师（点击切换模式）";
            t[(int)TextKey.GridHintRandomPerLevel] = "每次开新局进图自动随机换厨师（点击切换模式）";
            t[(int)TextKey.GridHintRandomRoll] = "手气随机：立刻随机换一个厨师";

            t[(int)TextKey.LobbyChangeChef] = "切换厨师";

            t[(int)TextKey.ConfigModName] = "厨房暖暖 快速载入";
            t[(int)TextKey.ConfigGroupChefSelection] = "选择厨师";
            t[(int)TextKey.ConfigGroupNetwork] = "联机网络";
            t[(int)TextKey.ConfigGridEnabledName] = "厨师网格选人";
            t[(int)TextKey.ConfigGridEnabledDesc] = "启用多人横排独立滚动厨师网格（含街机大厅与世界地图入口）。关闭后恢复原版轮播选择。";
            t[(int)TextKey.ConfigGridDensityName] = "单人网格密度";
            t[(int)TextKey.ConfigGridDensityDesc] = "调整单人选人界面的头像大小。头像越大，每页显示的厨师越少。";
            t[(int)TextKey.ConfigGridDensitySpacious] = "宽松 (6×4)";
            t[(int)TextKey.ConfigGridDensityCozy] = "舒适 (7×5)";
            t[(int)TextKey.ConfigGridDensityStandard] = "标准 (9×6)";
            t[(int)TextKey.ConfigRandomChefName] = "随机厨师";
            t[(int)TextKey.ConfigRandomChefDesc] = "自动从可用厨师中随机抽取（多人同屏尽量不重样，保留帽子设置）：关闭、每次重开游戏随机一次、或每次开新局进图随机一次。";
            t[(int)TextKey.ConfigRandomChefOff] = "关闭";
            t[(int)TextKey.ConfigRandomChefStartup] = "每次启动随机";
            t[(int)TextKey.ConfigRandomChefPerLevel] = "每局进图随机";
            t[(int)TextKey.ConfigShareAppearancesName] = "联机共享外观包";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "开启后自动向同房间玩家共享公开的额外厨师与帽子文件包；关闭后不向他人上传（标记 PRIVATE 的项始终不上传；对方本地已安装同款时仍可匹配显示）。";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "最大上传速度（KiB/s）";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "联机共享自定义外观时的总上传限速（32–8192 KiB/s），所有上传共用此上限。下次进入房间时生效。";
            t[(int)TextKey.ConsentTitle] = "联机厨师显示说明";
            t[(int)TextKey.ConsentTermsHeading] = "联机时队友能看到我的自制厨师吗？";
            t[(int)TextKey.ConsentTermsBody] = "开启后，哪怕队友没装你的自制厨师或帽子，也能直接看到你的外观（仅显示，不会加进队友的列表）。\n如果队友本来就装了同款，不管开不开都能互相看到；设为「私有」的厨师和帽子绝不会发给别人。";
            t[(int)TextKey.ConsentGuideHeading] = "在哪里随时开关或设为私有？";
            t[(int)TextKey.ConsentGuideBody] = "1. 总开关：在「选择厨师」界面顶部点击「联机分享」。\n2. 单个厨师私有：选中自制厨师，点击「额外厨师 · 公开/私有」。\n3. 单个帽子私有：切换到自制帽子，点击右侧的锁图标即可切换。";
            t[(int)TextKey.ConsentToggleTitle] = "联机时让队友看到我的自制厨师和帽子";
            t[(int)TextKey.ConsentToggleDescOff] = "已关闭：没装同款的队友会看到官方厨师（可随时在「选择厨师」顶部切换）";
            t[(int)TextKey.ConsentToggleDescOn] = "已开启：队友也能看到你未设为「私有」的自制厨师和帽子（可随时在「选择厨师」顶部切换）";
            t[(int)TextKey.ConsentConfirmOff] = "确认（保持关闭）";
            t[(int)TextKey.ConsentConfirmOn] = "确认并开启";
            return t;
        }

        private static string[] BuildChineseTraditional()
        {
            string[] t = NewTable();
            t[(int)TextKey.DialogDefaultInvalid] = "預設廚師不可用";
            t[(int)TextKey.DialogMissingInfo] = "缺少 INFO 檔案：{0}";
            t[(int)TextKey.DialogMissingTexture] = "缺少主貼圖：{0}";
            t[(int)TextKey.DialogNameConflict] = "名稱衝突：{0}、{1}";
            t[(int)TextKey.DialogHatInvalid] = "帽子不可用：{0}";
            t[(int)TextKey.ShareDecodedLimit] = "無法分享「{0}」。模型與貼圖合計超過 {1} MiB。";
            t[(int)TextKey.ShareTransferLimit] = "無法分享「{0}」。連線套件超過 {1} MiB。";
            t[(int)TextKey.ShareProtocolV1Limit] = "「{0}」超出舊版接收限制。舊版隊友可更新外掛或在本機安裝同款。";
            t[(int)TextKey.MigrationTitle] = "移轉舊版廚師";
            t[(int)TextKey.MigrationPrompt] = "{0}   {1}\n要移轉這裡的廚師、帽子和偏好設定嗎？舊版檔案將移至 BepInEx/plugin-backups。";
            t[(int)TextKey.MigrationAccept] = "移轉";
            t[(int)TextKey.MigrationNext] = "下一個";
            t[(int)TextKey.MigrationLater] = "稍後";
            t[(int)TextKey.MigrationProgress] = "正在移轉廚師和帽子，請勿關閉遊戲。";
            t[(int)TextKey.MigrationDone] = "移轉完成。舊版檔案已備份至 BepInEx/plugin-backups。";
            t[(int)TextKey.MigrationFailed] = "移轉未完成。請檢查新版廚師清單和檔案讀寫權限，再重新啟動遊戲。";

            t[(int)TextKey.GridTitle] = "選擇廚師 · {0} 位廚師";
            t[(int)TextKey.GridBack] = "返回 P1";
            t[(int)TextKey.EditList] = "編輯清單";
            t[(int)TextKey.EditActive] = "已啟用";
            t[(int)TextKey.EditInactive] = "未啟用";
            t[(int)TextKey.EditFirst] = "設為首位";
            t[(int)TextKey.EditLobby] = "大廳快速切換";
            t[(int)TextKey.EditReload] = "重新讀取";
            t[(int)TextKey.EditError] = "儲存失敗";
            t[(int)TextKey.EditChanged] = "檔案已變更";
            t[(int)TextKey.EditSaved] = "已儲存";
            t[(int)TextKey.EditKeep] = "請保留一位已解鎖的官方廚師";
            t[(int)TextKey.EditPreview] = "廚師預覽";
            t[(int)TextKey.EditHover] = "點擊頭像選取廚師";
            t[(int)TextKey.EditDrag] = "拖曳排序";
            t[(int)TextKey.EditDefault] = "預設廚師";
            t[(int)TextKey.EditEnable] = "啟用廚師";
            t[(int)TextKey.EditDisable] = "停用廚師";
            t[(int)TextKey.EditEarlier] = "前移";
            t[(int)TextKey.EditLater] = "後移";
            t[(int)TextKey.EditInactiveHint] = "啟用後可調整順序和帽子";
            t[(int)TextKey.EditReadError] = "讀取檔案失敗";
            t[(int)TextKey.EditApplyError] = "已儲存，重新整理失敗";
            t[(int)TextKey.GridPlayerReady] = "P{0} 已確認";
            t[(int)TextKey.GridPlayerSelecting] = "P{0} 選擇中";
            t[(int)TextKey.GridLocked] = "未解鎖";
            t[(int)TextKey.GridNoAvailableChefs] = "沒有可選廚師";
            t[(int)TextKey.GridPreviewFailed] = "預覽失敗";
            t[(int)TextKey.GridPreviewLoading] = "載入預覽…";
            t[(int)TextKey.GridKindOriginal] = "官方廚師";
            t[(int)TextKey.GridKindCustom] = "自訂廚師";
            t[(int)TextKey.GridHatDefault] = "預設帽子";
            t[(int)TextKey.GridHatNone] = "無帽子";
            t[(int)TextKey.GridHatFancy] = "廚師帽";
            t[(int)TextKey.GridHatSanta] = "聖誕帽";
            t[(int)TextKey.GridHatBaseballcap] = "棒球帽";
            t[(int)TextKey.GridHintCycleHat] = "按 {0} 更換帽子";
            t[(int)TextKey.GridAcceptUnavailable] = "無法選擇";
            t[(int)TextKey.GridAcceptEdit] = "重新選擇";
            t[(int)TextKey.GridAcceptReady] = "確認";
            t[(int)TextKey.GridTeamReady] = "已確認 {0} / {1}";
            t[(int)TextKey.GridShareOn] = "連線分享：開";
            t[(int)TextKey.GridShareOff] = "連線分享：關";
            t[(int)TextKey.GridChefPublic] = "自訂廚師 · 公開";
            t[(int)TextKey.GridChefPrivate] = "自訂廚師 · 私有";
            t[(int)TextKey.GridHintChefPublic] = "公開：連線時隊友能看到這個廚師（點擊設為私有）";
            t[(int)TextKey.GridHintChefPrivate] = "私有：不會傳給隊友，只留給自己看（點擊恢復公開）";
            t[(int)TextKey.GridHintHatPublic] = "帽子公開：連線時隊友能看到這頂帽子（點擊設為私有）";
            t[(int)TextKey.GridHintHatPrivate] = "帽子私有：不會傳給隊友，只留給自己看（點擊恢復公開）";
            t[(int)TextKey.GridHintShareGlobalOff] = "連線分享已關閉：沒裝同款的隊友會看到官方廚師";
            t[(int)TextKey.GridHintShareInfo] = "檢視連線廚師顯示說明與隱私設定指引";
            t[(int)TextKey.GridRandomOff] = "隨機：關";
            t[(int)TextKey.GridRandomStartup] = "隨機：啟動";
            t[(int)TextKey.GridRandomPerLevel] = "隨機：每局";
            t[(int)TextKey.GridHintRandomOff] = "隨機廚師已關閉（點擊切換：每次啟動 / 每局進圖）";
            t[(int)TextKey.GridHintRandomStartup] = "每次重開遊戲隨機選一個廚師（點擊切換模式）";
            t[(int)TextKey.GridHintRandomPerLevel] = "每次開新局進圖自動隨機換廚師（點擊切換模式）";
            t[(int)TextKey.GridHintRandomRoll] = "手氣隨機：立刻隨機換一個廚師";

            t[(int)TextKey.LobbyChangeChef] = "切換廚師";

            t[(int)TextKey.ConfigModName] = "廚房暖暖 快速載入";
            t[(int)TextKey.ConfigGroupChefSelection] = "選擇廚師";
            t[(int)TextKey.ConfigGroupNetwork] = "連線網路";
            t[(int)TextKey.ConfigGridEnabledName] = "廚師網格選角";
            t[(int)TextKey.ConfigGridEnabledDesc] = "啟用多人橫排獨立捲動廚師網格（含街機大廳與世界地圖入口）。關閉後恢復原版輪播選擇。";
            t[(int)TextKey.ConfigGridDensityName] = "單人網格密度";
            t[(int)TextKey.ConfigGridDensityDesc] = "調整單人選角畫面的頭像大小。頭像越大，每頁顯示的廚師越少。";
            t[(int)TextKey.ConfigGridDensitySpacious] = "寬鬆 (6×4)";
            t[(int)TextKey.ConfigGridDensityCozy] = "舒適 (7×5)";
            t[(int)TextKey.ConfigGridDensityStandard] = "標準 (9×6)";
            t[(int)TextKey.ConfigRandomChefName] = "隨機廚師";
            t[(int)TextKey.ConfigRandomChefDesc] = "自動從可用廚師中隨機抽取（多人同屏盡量不重樣，保留帽子設定）：關閉、每次重開遊戲隨機一次、或每次開新局進圖隨機一次。";
            t[(int)TextKey.ConfigRandomChefOff] = "關閉";
            t[(int)TextKey.ConfigRandomChefStartup] = "每次啟動隨機";
            t[(int)TextKey.ConfigRandomChefPerLevel] = "每局進圖隨機";
            t[(int)TextKey.ConfigShareAppearancesName] = "連線分享外觀包";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "開啟後自動向同房間玩家分享公開的自訂廚師與帽子檔案包；關閉後不向他人上傳（標記 PRIVATE 的項目一律不上傳；對方本機已安裝同款時仍可配對顯示）。";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "最大上傳速度（KiB/s）";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "連線分享自訂外觀時的總上傳限速（32–8192 KiB/s），所有上傳共用此上限。下次進入房間時生效。";
            t[(int)TextKey.ConsentTitle] = "連線廚師顯示說明";
            t[(int)TextKey.ConsentTermsHeading] = "連線時隊友能看到我的自訂廚師嗎？";
            t[(int)TextKey.ConsentTermsBody] = "開啟後，就算隊友沒裝你的自訂廚師或帽子，也能直接看到你的外觀（僅供顯示，不會加入隊友清單）。\n如果隊友本來就裝了同款，無論開關都能互相看到；設為「私有」的廚師與帽子絕不會傳給別人。";
            t[(int)TextKey.ConsentGuideHeading] = "在哪裡隨時開關或設為私有？";
            t[(int)TextKey.ConsentGuideBody] = "1. 總開關：在「選擇廚師」介面頂部點擊「連線分享」。\n2. 單個廚師私有：選中自訂廚師，點擊「自訂廚師 · 公開/私有」。\n3. 單個帽子私有：切換到自訂帽子，點擊右側的鎖圖示即可切換。";
            t[(int)TextKey.ConsentToggleTitle] = "連線時讓隊友看到我的自訂廚師和帽子";
            t[(int)TextKey.ConsentToggleDescOff] = "已關閉：沒裝同款的隊友會看到官方廚師（可隨時在「選擇廚師」頂部切換）";
            t[(int)TextKey.ConsentToggleDescOn] = "已開啟：隊友也能看到你未設為「私有」的自訂廚師與帽子（可隨時在「選擇廚師」頂部切換）";
            t[(int)TextKey.ConsentConfirmOff] = "確認（保持關閉）";
            t[(int)TextKey.ConsentConfirmOn] = "確認並開啟";
            return t;
        }

        private static string[] BuildJapanese()
        {
            string[] t = NewTable();
            t[(int)TextKey.DialogDefaultInvalid] = "デフォルトシェフが無効です";
            t[(int)TextKey.DialogMissingInfo] = "INFO ファイルがありません：{0}";
            t[(int)TextKey.DialogMissingTexture] = "メインテクスチャがありません：{0}";
            t[(int)TextKey.DialogNameConflict] = "名前が重複しています：{0}、{1}";
            t[(int)TextKey.DialogHatInvalid] = "無効な帽子：{0}";
            t[(int)TextKey.ShareDecodedLimit] = "「{0}」はモデルとテクスチャの合計が {1} MiB を超えるため共有できません。";
            t[(int)TextKey.ShareTransferLimit] = "「{0}」はパッケージが {1} MiB を超えるため共有できません。";
            t[(int)TextKey.ShareProtocolV1Limit] = "「{0}」は旧版の上限を超えています。旧版の仲間は更新するか、同じ外見を個別に導入してください。";
            t[(int)TextKey.MigrationTitle] = "シェフの移行";
            t[(int)TextKey.MigrationPrompt] = "{0}   {1}\nこのフォルダーのシェフ、帽子、設定を移行しますか？ 元のファイルは BepInEx/plugin-backups に移動します。";
            t[(int)TextKey.MigrationAccept] = "移行する";
            t[(int)TextKey.MigrationNext] = "次へ";
            t[(int)TextKey.MigrationLater] = "後で";
            t[(int)TextKey.MigrationProgress] = "シェフと帽子を移行しています。ゲームを終了しないでください。";
            t[(int)TextKey.MigrationDone] = "移行しました。元のファイルは BepInEx/plugin-backups にあります。";
            t[(int)TextKey.MigrationFailed] = "移行できませんでした。現在のシェフ一覧とファイルのアクセス権を確認し、ゲームを再起動してください。";

            t[(int)TextKey.GridTitle] = "シェフ選択 · {0} 人";
            t[(int)TextKey.GridBack] = "戻る P1";
            t[(int)TextKey.EditList] = "リスト編集";
            t[(int)TextKey.EditActive] = "有効";
            t[(int)TextKey.EditInactive] = "無効";
            t[(int)TextKey.EditFirst] = "先頭へ";
            t[(int)TextKey.EditLobby] = "ロビー切替";
            t[(int)TextKey.EditReload] = "再読込";
            t[(int)TextKey.EditError] = "保存失敗";
            t[(int)TextKey.EditChanged] = "ファイル変更あり";
            t[(int)TextKey.EditSaved] = "保存済み";
            t[(int)TextKey.EditKeep] = "解放済みの公式シェフを1人残してください";
            t[(int)TextKey.EditPreview] = "シェフのプレビュー";
            t[(int)TextKey.EditHover] = "アイコンをクリックして選択";
            t[(int)TextKey.EditDrag] = "ドラッグで並べ替え";
            t[(int)TextKey.EditDefault] = "初期シェフ";
            t[(int)TextKey.EditEnable] = "シェフを有効化";
            t[(int)TextKey.EditDisable] = "シェフを無効化";
            t[(int)TextKey.EditEarlier] = "前へ";
            t[(int)TextKey.EditLater] = "後へ";
            t[(int)TextKey.EditInactiveHint] = "有効にすると順番と帽子を変更できます";
            t[(int)TextKey.EditReadError] = "読み込み失敗";
            t[(int)TextKey.EditApplyError] = "保存完了、反映に失敗";
            t[(int)TextKey.GridPlayerReady] = "P{0} 準備完了";
            t[(int)TextKey.GridPlayerSelecting] = "P{0} 選択中";
            t[(int)TextKey.GridLocked] = "未解放";
            t[(int)TextKey.GridNoAvailableChefs] = "選択可能なシェフがいません";
            t[(int)TextKey.GridPreviewFailed] = "プレビュー失敗";
            t[(int)TextKey.GridPreviewLoading] = "読み込み中…";
            t[(int)TextKey.GridKindOriginal] = "公式シェフ";
            t[(int)TextKey.GridKindCustom] = "カスタムシェフ";
            t[(int)TextKey.GridHatDefault] = "デフォルト帽";
            t[(int)TextKey.GridHatNone] = "帽子なし";
            t[(int)TextKey.GridHatFancy] = "コック帽";
            t[(int)TextKey.GridHatSanta] = "サンタ帽";
            t[(int)TextKey.GridHatBaseballcap] = "ベースボール帽";
            t[(int)TextKey.GridHintCycleHat] = "{0} で帽子を切替";
            t[(int)TextKey.GridAcceptUnavailable] = "選択不可";
            t[(int)TextKey.GridAcceptEdit] = "変更";
            t[(int)TextKey.GridAcceptReady] = "決定";
            t[(int)TextKey.GridTeamReady] = "{0} / {1} 準備完了";
            t[(int)TextKey.GridShareOn] = "共有: オン";
            t[(int)TextKey.GridShareOff] = "共有: オフ";
            t[(int)TextKey.GridChefPublic] = "カスタム · 公開";
            t[(int)TextKey.GridChefPrivate] = "カスタム · 非公開";
            t[(int)TextKey.GridHintChefPublic] = "公開：部屋へ共有（クリックで非公開）";
            t[(int)TextKey.GridHintChefPrivate] = "非公開：他人へ送信しません（クリックで公開）";
            t[(int)TextKey.GridHintHatPublic] = "帽子公開：部屋へ共有（クリックで非公開）";
            t[(int)TextKey.GridHintHatPrivate] = "帽子非公開：他人へ送信しません（クリックで公開）";
            t[(int)TextKey.GridHintShareGlobalOff] = "全体共有がオフ：外見パックは送信されません";
            t[(int)TextKey.GridHintShareInfo] = "外見共有の規約とガイドを表示";
            t[(int)TextKey.GridRandomOff] = "ランダム: オフ";
            t[(int)TextKey.GridRandomStartup] = "ランダム: 起動時";
            t[(int)TextKey.GridRandomPerLevel] = "ランダム: 毎試合";
            t[(int)TextKey.GridHintRandomOff] = "ランダムシェフはオフ（クリックで起動時/毎試合に切替）";
            t[(int)TextKey.GridHintRandomStartup] = "ゲーム起動ごとにランダムなシェフを選択（クリックで切替）";
            t[(int)TextKey.GridHintRandomPerLevel] = "ステージ開始ごとにランダムなシェフへ変更（クリックで切替）";
            t[(int)TextKey.GridHintRandomRoll] = "今すぐランダムなシェフに変更";

            t[(int)TextKey.LobbyChangeChef] = "シェフ変更";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "シェフ選択";
            t[(int)TextKey.ConfigGroupNetwork] = "ネットワーク";
            t[(int)TextKey.ConfigGridEnabledName] = "シェフグリッド";
            t[(int)TextKey.ConfigGridEnabledDesc] = "プレイヤーごとの横並びグリッド選択画面を表示します。オフにすると元のカルーセル選択に戻ります。";
            t[(int)TextKey.ConfigGridDensityName] = "1人用グリッド密度";
            t[(int)TextKey.ConfigGridDensityDesc] = "1人プレイのシェフ選択画面でアイコンの大きさを調整します。大きくすると一度に表示できる人数が減ります。";
            t[(int)TextKey.ConfigGridDensitySpacious] = "ゆったり (6×4)";
            t[(int)TextKey.ConfigGridDensityCozy] = "快適 (7×5)";
            t[(int)TextKey.ConfigGridDensityStandard] = "標準 (9×6)";
            t[(int)TextKey.ConfigRandomChefName] = "ランダムシェフ";
            t[(int)TextKey.ConfigRandomChefDesc] = "使用可能なシェフから自動でランダム選択します（重複を回避・帽子は維持）：オフ、起動時に1回、またはステージ開始ごと。";
            t[(int)TextKey.ConfigRandomChefOff] = "オフ";
            t[(int)TextKey.ConfigRandomChefStartup] = "起動時にランダム";
            t[(int)TextKey.ConfigRandomChefPerLevel] = "ステージごとにランダム";
            t[(int)TextKey.ConfigShareAppearancesName] = "外見パックを共有";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "公開設定のカスタムシェフ・帽子パックを同室プレイヤーへ自動共有します。オフにすると送信しません（PRIVATE 指定は常に未送信。相手が同一ファイルを所持していれば表示されます）。";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "最大アップロード速度 (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "マルチプレイで外見を共有する際の合計アップロード上限（32～8192 KiB/s）。次回の部屋参加時から反映されます。";
            t[(int)TextKey.ConsentTitle] = "カスタムシェフの表示設定";
            t[(int)TextKey.ConsentTermsHeading] = "仲間に自分のカスタムシェフは見えますか？";
            t[(int)TextKey.ConsentTermsBody] = "オンにすると、仲間が未導入のカスタムシェフや帽子もそのまま表示されます（表示のみで相手のリストには入りません）。\n仲間も同じものを入れている場合はオフでも見えます。「非公開」にしたものは相手に送られません。";
            t[(int)TextKey.ConsentGuideHeading] = "いつでも切替・非公開にする場所";
            t[(int)TextKey.ConsentGuideBody] = "1. 全体スイッチ：「シェフ選択」画面の上部で「共有」をクリック。\n2. シェフを非公開：カスタムシェフを選び「カスタム · 公開/非公開」をクリック。\n3. 帽子を非公開：カスタム帽子を選び、右側の鍵アイコンをクリック。";
            t[(int)TextKey.ConsentToggleTitle] = "マルチプレイで仲間に自分のカスタムシェフと帽子を見せる";
            t[(int)TextKey.ConsentToggleDescOff] = "オフ：未導入の仲間には公式シェフが表示されます（「シェフ選択」上部でいつでも変更可）";
            t[(int)TextKey.ConsentToggleDescOn] = "オン：公開中のカスタムシェフと帽子が仲間にも見えます（「シェフ選択」上部でいつでも変更可）";
            t[(int)TextKey.ConsentConfirmOff] = "確定（オフのまま）";
            t[(int)TextKey.ConsentConfirmOn] = "確定してオンにする";
            return t;
        }

        private static string[] BuildKorean()
        {
            string[] t = NewTable();
            t[(int)TextKey.DialogDefaultInvalid] = "기본 셰프를 사용할 수 없습니다";
            t[(int)TextKey.DialogMissingInfo] = "INFO 파일 누락: {0}";
            t[(int)TextKey.DialogMissingTexture] = "기본 텍스처 누락: {0}";
            t[(int)TextKey.DialogNameConflict] = "이름 충돌: {0}, {1}";
            t[(int)TextKey.DialogHatInvalid] = "사용할 수 없는 모자: {0}";
            t[(int)TextKey.ShareDecodedLimit] = "{0} 공유 불가. 모델과 텍스처의 합계가 {1} MiB를 초과합니다.";
            t[(int)TextKey.ShareTransferLimit] = "{0} 공유 불가. 패키지가 {1} MiB를 초과합니다.";
            t[(int)TextKey.ShareProtocolV1Limit] = "{0}은 구버전의 제한을 초과합니다. 구버전 팀원은 플러그인을 업데이트하거나 같은 외형을 직접 설치하세요.";
            t[(int)TextKey.MigrationTitle] = "요리사 이전";
            t[(int)TextKey.MigrationPrompt] = "{0}   {1}\n이 폴더의 요리사, 모자, 설정을 옮길까요? 원본 파일은 BepInEx/plugin-backups로 이동합니다.";
            t[(int)TextKey.MigrationAccept] = "이전";
            t[(int)TextKey.MigrationNext] = "다음";
            t[(int)TextKey.MigrationLater] = "나중에";
            t[(int)TextKey.MigrationProgress] = "요리사와 모자를 옮기고 있습니다. 게임을 종료하지 마세요.";
            t[(int)TextKey.MigrationDone] = "이전이 완료되었습니다. 원본 파일은 BepInEx/plugin-backups에 있습니다.";
            t[(int)TextKey.MigrationFailed] = "이전하지 못했습니다. 현재 요리사 목록과 파일 권한을 확인한 후 게임을 다시 시작하세요.";

            t[(int)TextKey.GridTitle] = "셰프 선택 · {0}명";
            t[(int)TextKey.GridBack] = "뒤로 P1";
            t[(int)TextKey.EditList] = "목록 편집";
            t[(int)TextKey.EditActive] = "활성";
            t[(int)TextKey.EditInactive] = "비활성";
            t[(int)TextKey.EditFirst] = "맨 앞으로";
            t[(int)TextKey.EditLobby] = "로비 전환";
            t[(int)TextKey.EditReload] = "새로고침";
            t[(int)TextKey.EditError] = "저장 실패";
            t[(int)TextKey.EditChanged] = "파일 변경됨";
            t[(int)TextKey.EditSaved] = "저장됨";
            t[(int)TextKey.EditKeep] = "잠금 해제된 공식 셰프를 한 명 남겨 주세요";
            t[(int)TextKey.EditPreview] = "셰프 미리보기";
            t[(int)TextKey.EditHover] = "초상화를 클릭해 선택";
            t[(int)TextKey.EditDrag] = "드래그하여 순서 변경";
            t[(int)TextKey.EditDefault] = "기본 셰프";
            t[(int)TextKey.EditEnable] = "셰프 활성화";
            t[(int)TextKey.EditDisable] = "셰프 비활성화";
            t[(int)TextKey.EditEarlier] = "앞으로";
            t[(int)TextKey.EditLater] = "뒤로";
            t[(int)TextKey.EditInactiveHint] = "활성화하면 순서와 모자를 바꿀 수 있습니다";
            t[(int)TextKey.EditReadError] = "파일 읽기 실패";
            t[(int)TextKey.EditApplyError] = "저장 완료, 적용 실패";
            t[(int)TextKey.GridPlayerReady] = "P{0} 준비 완료";
            t[(int)TextKey.GridPlayerSelecting] = "P{0} 선택 중";
            t[(int)TextKey.GridLocked] = "잠김";
            t[(int)TextKey.GridNoAvailableChefs] = "선택 가능한 셰프 없음";
            t[(int)TextKey.GridPreviewFailed] = "미리보기 실패";
            t[(int)TextKey.GridPreviewLoading] = "불러오는 중…";
            t[(int)TextKey.GridKindOriginal] = "공식 셰프";
            t[(int)TextKey.GridKindCustom] = "커스텀 셰프";
            t[(int)TextKey.GridHatDefault] = "기본 모자";
            t[(int)TextKey.GridHatNone] = "모자 없음";
            t[(int)TextKey.GridHatFancy] = "셰프 모자";
            t[(int)TextKey.GridHatSanta] = "산타 모자";
            t[(int)TextKey.GridHatBaseballcap] = "야구 모자";
            t[(int)TextKey.GridHintCycleHat] = "{0} 키로 모자 변경";
            t[(int)TextKey.GridAcceptUnavailable] = "선택 불가";
            t[(int)TextKey.GridAcceptEdit] = "다시 선택";
            t[(int)TextKey.GridAcceptReady] = "확인";
            t[(int)TextKey.GridTeamReady] = "{0} / {1} 준비 완료";
            t[(int)TextKey.GridShareOn] = "공유: 켜짐";
            t[(int)TextKey.GridShareOff] = "공유: 꺼짐";
            t[(int)TextKey.GridChefPublic] = "커스텀 · 공개";
            t[(int)TextKey.GridChefPrivate] = "커스텀 · 비공개";
            t[(int)TextKey.GridHintChefPublic] = "공개: 방에 공유됨 (클릭하여 비공개)";
            t[(int)TextKey.GridHintChefPrivate] = "비공개: 업로드 안 함 (클릭하여 공개)";
            t[(int)TextKey.GridHintHatPublic] = "모자 공개: 방에 공유됨 (클릭하여 비공개)";
            t[(int)TextKey.GridHintHatPrivate] = "모자 비공개: 업로드 안 함 (클릭하여 공개)";
            t[(int)TextKey.GridHintShareGlobalOff] = "전체 공유 꺼짐: 외모 팩을 업로드하지 않습니다";
            t[(int)TextKey.GridHintShareInfo] = "외모 공유 약관 및 안내 보기";
            t[(int)TextKey.GridRandomOff] = "랜덤: 꺼짐";
            t[(int)TextKey.GridRandomStartup] = "랜덤: 시작 시";
            t[(int)TextKey.GridRandomPerLevel] = "랜덤: 매 판";
            t[(int)TextKey.GridHintRandomOff] = "랜덤 셰프 꺼짐 (클릭하여 시작 시 / 매 판 전환)";
            t[(int)TextKey.GridHintRandomStartup] = "게임을 새로 켤 때마다 랜덤 셰프 선택 (클릭하여 전환)";
            t[(int)TextKey.GridHintRandomPerLevel] = "새 스테이지에 들어갈 때마다 랜덤 셰프 변경 (클릭하여 전환)";
            t[(int)TextKey.GridHintRandomRoll] = "지금 바로 랜덤 셰프로 변경";

            t[(int)TextKey.LobbyChangeChef] = "셰프 변경";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "셰프 선택";
            t[(int)TextKey.ConfigGroupNetwork] = "네트워크";
            t[(int)TextKey.ConfigGridEnabledName] = "셰프 그리드";
            t[(int)TextKey.ConfigGridEnabledDesc] = "플레이어별 가로 스크롤 셰프 그리드 패널을 표시합니다. 끄면 기본 회전식 선택 화면으로 돌아갑니다.";
            t[(int)TextKey.ConfigGridDensityName] = "1인 그리드 밀도";
            t[(int)TextKey.ConfigGridDensityDesc] = "1인 셰프 선택 화면의 초상화 크기를 조절합니다. 초상화가 클수록 한 화면에 표시되는 셰프 수가 줄어듭니다.";
            t[(int)TextKey.ConfigGridDensitySpacious] = "넓게 (6×4)";
            t[(int)TextKey.ConfigGridDensityCozy] = "편안하게 (7×5)";
            t[(int)TextKey.ConfigGridDensityStandard] = "표준 (9×6)";
            t[(int)TextKey.ConfigRandomChefName] = "랜덤 셰프";
            t[(int)TextKey.ConfigRandomChefDesc] = "사용 가능한 셰프 중에서 무작위로 선택합니다(로컬 멀티플레이 중복 회피, 모자 유지): 꺼짐 / 실행 시 1회 / 매 판 시작 시.";
            t[(int)TextKey.ConfigRandomChefOff] = "꺼짐";
            t[(int)TextKey.ConfigRandomChefStartup] = "게임 시작 시 랜덤";
            t[(int)TextKey.ConfigRandomChefPerLevel] = "매 판 시작 시 랜덤";
            t[(int)TextKey.ConfigShareAppearancesName] = "외모 패키지 공유";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "공개 커스텀 셰프 및 모자 패키지를 로비 플레이어에게 자동 업로드합니다. 끄면 업로드하지 않습니다(PRIVATE 항목은 항상 업로드 제외, 동일한 로컬 파일이 있으면 표시됨).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "최대 업로드 속도 (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "멀티플레이 외모 공유 시 전체 업로드 속도 제한(32~8192 KiB/s)입니다. 다음 방 세션부터 적용됩니다.";
            t[(int)TextKey.ConsentTitle] = "커스텀 셰프 표시 안내";
            t[(int)TextKey.ConsentTermsHeading] = "함께하는 팀원에게 내 커스텀 셰프가 보이나요?";
            t[(int)TextKey.ConsentTermsBody] = "켜면 팀원이 설치하지 않은 내 커스텀 셰프와 모자도 그대로 볼 수 있습니다(화면 표시 전용, 상대 목록에는 추가되지 않음).\n팀원이 이미 같은 셰프나 모자를 설치했다면 꺼져 있어도 서로 보입니다. 비공개 항목은 전송되지 않습니다.";
            t[(int)TextKey.ConsentGuideHeading] = "언제든지 바꾸거나 비공개로 설정하는 곳";
            t[(int)TextKey.ConsentGuideBody] = "1. 전체 스위치: 「셰프 선택」 화면 상단에서 「공유」를 클릭.\n2. 셰프 하나 숨기기: 커스텀 셰프를 고르고 「커스텀 · 공개/비공개」 클릭.\n3. 모자 하나 숨기기: 커스텀 모자를 고르고 오른쪽 자물쇠 아이콘 클릭.";
            t[(int)TextKey.ConsentToggleTitle] = "멀티플레이에서 팀원에게 내 커스텀 셰프와 모자 보여주기";
            t[(int)TextKey.ConsentToggleDescOff] = "꺼짐: 미설치 팀원에게는 공식 셰프로 보임 (「셰프 선택」 상단에서 언제든 변경)";
            t[(int)TextKey.ConsentToggleDescOn] = "켜짐: 공개 커스텀 셰프와 모자가 팀원에게 보임 (「셰프 선택」 상단에서 언제든 변경)";
            t[(int)TextKey.ConsentConfirmOff] = "확인 (꺼짐 유지)";
            t[(int)TextKey.ConsentConfirmOn] = "확인하고 켜기";
            return t;
        }

        private static string[] BuildFrench()
        {
            string[] t = NewTable();
            t[(int)TextKey.DialogDefaultInvalid] = "Chef par défaut invalide";
            t[(int)TextKey.DialogMissingInfo] = "Fichier INFO manquant : {0}";
            t[(int)TextKey.DialogMissingTexture] = "Texture principale manquante : {0}";
            t[(int)TextKey.DialogNameConflict] = "Conflit de noms : {0}, {1}";
            t[(int)TextKey.DialogHatInvalid] = "Chapeau invalide : {0}";
            t[(int)TextKey.ShareDecodedLimit] = "Partage de {0} impossible. Les modèles et textures dépassent {1} MiB.";
            t[(int)TextKey.ShareTransferLimit] = "Partage de {0} impossible. Le paquet dépasse {1} MiB.";
            t[(int)TextKey.ShareProtocolV1Limit] = "{0} dépasse les limites des anciennes versions. Vos coéquipiers peuvent mettre à jour le mod ou installer cette apparence.";
            t[(int)TextKey.MigrationTitle] = "Migration des chefs";
            t[(int)TextKey.MigrationPrompt] = "{0}   {1}\nTransférer les chefs, chapeaux et réglages de ce dossier ? Les fichiers d’origine seront déplacés vers BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationAccept] = "Transférer";
            t[(int)TextKey.MigrationNext] = "Suivant";
            t[(int)TextKey.MigrationLater] = "Plus tard";
            t[(int)TextKey.MigrationProgress] = "Transfert des chefs et des chapeaux en cours. Gardez le jeu ouvert.";
            t[(int)TextKey.MigrationDone] = "Transfert terminé. Les fichiers d’origine se trouvent dans BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationFailed] = "Transfert interrompu. Vérifiez la liste actuelle et les droits d’accès aux fichiers avant de relancer le jeu.";

            t[(int)TextKey.GridTitle] = "CHEFS · {0}";
            t[(int)TextKey.GridBack] = "RETOUR P1";
            t[(int)TextKey.EditList] = "Modifier";
            t[(int)TextKey.EditActive] = "Activés";
            t[(int)TextKey.EditInactive] = "Désactivés";
            t[(int)TextKey.EditFirst] = "En tête";
            t[(int)TextKey.EditLobby] = "Changer au salon";
            t[(int)TextKey.EditReload] = "Relire";
            t[(int)TextKey.EditError] = "Échec de sauvegarde";
            t[(int)TextKey.EditChanged] = "Fichier modifié";
            t[(int)TextKey.EditSaved] = "Enregistré";
            t[(int)TextKey.EditKeep] = "Gardez un chef officiel débloqué";
            t[(int)TextKey.EditPreview] = "Aperçu du chef";
            t[(int)TextKey.EditHover] = "Cliquez sur un portrait pour choisir";
            t[(int)TextKey.EditDrag] = "Glisser pour réordonner";
            t[(int)TextKey.EditDefault] = "Par défaut";
            t[(int)TextKey.EditEnable] = "Activer le chef";
            t[(int)TextKey.EditDisable] = "Désactiver le chef";
            t[(int)TextKey.EditEarlier] = "Avancer";
            t[(int)TextKey.EditLater] = "Reculer";
            t[(int)TextKey.EditInactiveHint] = "Activez le chef pour changer son rang et son chapeau";
            t[(int)TextKey.EditReadError] = "Lecture impossible";
            t[(int)TextKey.EditApplyError] = "Enregistré, actualisation impossible";
            t[(int)TextKey.GridPlayerReady] = "P{0} PRÊT";
            t[(int)TextKey.GridPlayerSelecting] = "P{0} SÉLECTION";
            t[(int)TextKey.GridLocked] = "VERROUILLÉ";
            t[(int)TextKey.GridNoAvailableChefs] = "AUCUN CHEF DISPONIBLE";
            t[(int)TextKey.GridPreviewFailed] = "ÉCHEC";
            t[(int)TextKey.GridPreviewLoading] = "CHARGEMENT…";
            t[(int)TextKey.GridKindOriginal] = "OFFICIEL";
            t[(int)TextKey.GridKindCustom] = "PERSONNALISÉ";
            t[(int)TextKey.GridHatDefault] = "CHAPEAU DÉFAUT";
            t[(int)TextKey.GridHatNone] = "SANS CHAPEAU";
            t[(int)TextKey.GridHatFancy] = "TOQUE";
            t[(int)TextKey.GridHatSanta] = "PÈRE NOËL";
            t[(int)TextKey.GridHatBaseballcap] = "CASQUETTE";
            t[(int)TextKey.GridHintCycleHat] = "Appuyez sur {0} pour changer";
            t[(int)TextKey.GridAcceptUnavailable] = "INDISPONIBLE";
            t[(int)TextKey.GridAcceptEdit] = "MODIFIER";
            t[(int)TextKey.GridAcceptReady] = "PRÊT";
            t[(int)TextKey.GridTeamReady] = "{0} / {1} PRÊTS";
            t[(int)TextKey.GridShareOn] = "PARTAGE : OUI";
            t[(int)TextKey.GridShareOff] = "PARTAGE : NON";
            t[(int)TextKey.GridChefPublic] = "PERSO · PUBLIC";
            t[(int)TextKey.GridChefPrivate] = "PERSO · PRIVÉ";
            t[(int)TextKey.GridHintChefPublic] = "Public : partagé en salon (cliquer pour passer en privé)";
            t[(int)TextKey.GridHintChefPrivate] = "Privé : jamais envoyé (cliquer pour partager)";
            t[(int)TextKey.GridHintHatPublic] = "Chapeau public : partagé en salon (cliquer pour privé)";
            t[(int)TextKey.GridHintHatPrivate] = "Chapeau privé : jamais envoyé (cliquer pour partager)";
            t[(int)TextKey.GridHintShareGlobalOff] = "Partage global désactivé : aucun paquet envoyé";
            t[(int)TextKey.GridHintShareInfo] = "Voir l'accord de partage et le guide de confidentialité";
            t[(int)TextKey.GridRandomOff] = "ALÉA. : NON";
            t[(int)TextKey.GridRandomStartup] = "ALÉA. : LANC.";
            t[(int)TextKey.GridRandomPerLevel] = "ALÉA. : NIVEAU";
            t[(int)TextKey.GridHintRandomOff] = "Chef aléatoire désactivé (cliquer pour changer de mode)";
            t[(int)TextKey.GridHintRandomStartup] = "Chef aléatoire au lancement du jeu (cliquer pour changer)";
            t[(int)TextKey.GridHintRandomPerLevel] = "Chef aléatoire à chaque nouveau niveau (cliquer pour changer)";
            t[(int)TextKey.GridHintRandomRoll] = "Choisir un chef au hasard maintenant";

            t[(int)TextKey.LobbyChangeChef] = "CHANGER CHEF";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Sélection du chef";
            t[(int)TextKey.ConfigGroupNetwork] = "Réseau";
            t[(int)TextKey.ConfigGridEnabledName] = "Grille des chefs";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Affiche des panneaux horizontaux indépendants avec grille déroulante des chefs. Désactivez pour utiliser le carrousel d'origine.";
            t[(int)TextKey.ConfigGridDensityName] = "Densité de la grille solo";
            t[(int)TextKey.ConfigGridDensityDesc] = "Réglez la taille des portraits dans la sélection de chef en solo. Les grands portraits affichent moins de chefs par page.";
            t[(int)TextKey.ConfigGridDensitySpacious] = "Aérée (6×4)";
            t[(int)TextKey.ConfigGridDensityCozy] = "Confortable (7×5)";
            t[(int)TextKey.ConfigGridDensityStandard] = "Standard (9×6)";
            t[(int)TextKey.ConfigRandomChefName] = "Chef aléatoire";
            t[(int)TextKey.ConfigRandomChefDesc] = "Choisit automatiquement un chef disponible au hasard (évite les doublons locaux, conserve les chapeaux) : Non, au lancement ou à chaque niveau.";
            t[(int)TextKey.ConfigRandomChefOff] = "Désactivé";
            t[(int)TextKey.ConfigRandomChefStartup] = "Au lancement";
            t[(int)TextKey.ConfigRandomChefPerLevel] = "Chaque niveau";
            t[(int)TextKey.ConfigShareAppearancesName] = "Partager les packs d'apparence";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Envoie automatiquement les chefs et chapeaux personnalisés publics aux joueurs du salon. Désactivez pour bloquer l'envoi (les éléments PRIVATE ne sont jamais envoyés).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Vitesse d'envoi max. (Kio/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Limite globale d'envoi pour le partage d'apparences en Kio/s (32–8192). Prend effet à la prochaine session de salon.";
            t[(int)TextKey.ConsentTitle] = "Affichage des chefs perso";
            t[(int)TextKey.ConsentTermsHeading] = "Mes coéquipiers voient-ils mes chefs perso ?";
            t[(int)TextKey.ConsentTermsBody] = "Si activé, vos coéquipiers voient vos chefs et chapeaux perso même s'ils ne les ont pas installés (affichage seul, jamais ajoutés à leur liste).\nS'ils ont déjà le même, ils le verront même si c'est désactivé. Les éléments Privés ne sont jamais envoyés.";
            t[(int)TextKey.ConsentGuideHeading] = "Où modifier ou rendre privé à tout moment";
            t[(int)TextKey.ConsentGuideBody] = "1. Bouton global : cliquez sur Partage en haut de l'écran Sélection du chef.\n2. Masquer un chef : choisissez un chef perso et cliquez sur Perso · Public/Privé.\n3. Masquer un chapeau : choisissez un chapeau perso et cliquez sur le cadenas à droite.";
            t[(int)TextKey.ConsentToggleTitle] = "Montrer mes chefs et chapeaux perso à mes coéquipiers";
            t[(int)TextKey.ConsentToggleDescOff] = "Désactivé : ceux sans le mod voient un chef officiel (modifiable en haut de la sélection)";
            t[(int)TextKey.ConsentToggleDescOn] = "Activé : vos coéquipiers voient vos chefs et chapeaux publics (modifiable en haut de la sélection)";
            t[(int)TextKey.ConsentConfirmOff] = "Confirmer (rester désactivé)";
            t[(int)TextKey.ConsentConfirmOn] = "Confirmer et activer";
            return t;
        }

        private static string[] BuildItalian()
        {
            string[] t = NewTable();
            t[(int)TextKey.DialogDefaultInvalid] = "Chef predefinito non valido";
            t[(int)TextKey.DialogMissingInfo] = "File INFO mancante: {0}";
            t[(int)TextKey.DialogMissingTexture] = "Texture principale mancante: {0}";
            t[(int)TextKey.DialogNameConflict] = "Conflitto di nomi: {0}, {1}";
            t[(int)TextKey.DialogHatInvalid] = "Cappello non valido: {0}";
            t[(int)TextKey.ShareDecodedLimit] = "Impossibile condividere {0}. Modelli e texture superano {1} MiB.";
            t[(int)TextKey.ShareTransferLimit] = "Impossibile condividere {0}. Il pacchetto supera {1} MiB.";
            t[(int)TextKey.ShareProtocolV1Limit] = "{0} supera i limiti delle versioni precedenti. I compagni possono aggiornare la mod o installare l’aspetto in locale.";
            t[(int)TextKey.MigrationTitle] = "Trasferisci gli chef";
            t[(int)TextKey.MigrationPrompt] = "{0}   {1}\nTrasferire chef, cappelli e preferenze da questa cartella? I file originali verranno spostati in BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationAccept] = "Trasferisci";
            t[(int)TextKey.MigrationNext] = "Avanti";
            t[(int)TextKey.MigrationLater] = "Più tardi";
            t[(int)TextKey.MigrationProgress] = "Trasferimento di chef e cappelli in corso. Lascia aperto il gioco.";
            t[(int)TextKey.MigrationDone] = "Trasferimento completato. I file originali sono in BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationFailed] = "Trasferimento non completato. Controlla l’elenco attuale e i permessi dei file, poi riavvia il gioco.";

            t[(int)TextKey.GridTitle] = "CHEF · {0}";
            t[(int)TextKey.GridBack] = "INDIETRO P1";
            t[(int)TextKey.EditList] = "Modifica";
            t[(int)TextKey.EditActive] = "Attivi";
            t[(int)TextKey.EditInactive] = "Inattivi";
            t[(int)TextKey.EditFirst] = "In cima";
            t[(int)TextKey.EditLobby] = "Cambio nella lobby";
            t[(int)TextKey.EditReload] = "Ricarica";
            t[(int)TextKey.EditError] = "Salvataggio fallito";
            t[(int)TextKey.EditChanged] = "File modificato";
            t[(int)TextKey.EditSaved] = "Salvato";
            t[(int)TextKey.EditKeep] = "Mantieni uno chef ufficiale sbloccato";
            t[(int)TextKey.EditPreview] = "Anteprima chef";
            t[(int)TextKey.EditHover] = "Clicca sul ritratto per selezionare";
            t[(int)TextKey.EditDrag] = "Trascina per riordinare";
            t[(int)TextKey.EditDefault] = "Predefinito";
            t[(int)TextKey.EditEnable] = "Attiva chef";
            t[(int)TextKey.EditDisable] = "Disattiva chef";
            t[(int)TextKey.EditEarlier] = "Anticipa";
            t[(int)TextKey.EditLater] = "Posticipa";
            t[(int)TextKey.EditInactiveHint] = "Attiva lo chef per cambiare posizione e cappello";
            t[(int)TextKey.EditReadError] = "Lettura non riuscita";
            t[(int)TextKey.EditApplyError] = "Salvato, aggiornamento fallito";
            t[(int)TextKey.GridPlayerReady] = "P{0} PRONTO";
            t[(int)TextKey.GridPlayerSelecting] = "P{0} SCELTA";
            t[(int)TextKey.GridLocked] = "BLOCCATO";
            t[(int)TextKey.GridNoAvailableChefs] = "NESSUN CHEF DISPONIBILE";
            t[(int)TextKey.GridPreviewFailed] = "ERRORE";
            t[(int)TextKey.GridPreviewLoading] = "CARICAMENTO…";
            t[(int)TextKey.GridKindOriginal] = "UFFICIALE";
            t[(int)TextKey.GridKindCustom] = "PERSONALIZZATO";
            t[(int)TextKey.GridHatDefault] = "CAPPELLO BASE";
            t[(int)TextKey.GridHatNone] = "SENZA CAPPELLO";
            t[(int)TextKey.GridHatFancy] = "CAPPELLO CHEF";
            t[(int)TextKey.GridHatSanta] = "BABBO NATALE";
            t[(int)TextKey.GridHatBaseballcap] = "BERRETTO";
            t[(int)TextKey.GridHintCycleHat] = "Premi {0} per cambiare";
            t[(int)TextKey.GridAcceptUnavailable] = "NON DISP.";
            t[(int)TextKey.GridAcceptEdit] = "MODIFICA";
            t[(int)TextKey.GridAcceptReady] = "PRONTO";
            t[(int)TextKey.GridTeamReady] = "{0} / {1} PRONTI";
            t[(int)TextKey.GridShareOn] = "CONDIV.: ON";
            t[(int)TextKey.GridShareOff] = "CONDIV.: OFF";
            t[(int)TextKey.GridChefPublic] = "PERS. · PUBBLICO";
            t[(int)TextKey.GridChefPrivate] = "PERS. · PRIVATO";
            t[(int)TextKey.GridHintChefPublic] = "Pubblico: condiviso in stanza (clicca per privato)";
            t[(int)TextKey.GridHintChefPrivate] = "Privato: mai inviato (clicca per condividere)";
            t[(int)TextKey.GridHintHatPublic] = "Cappello pubblico: condiviso (clicca per privato)";
            t[(int)TextKey.GridHintHatPrivate] = "Cappello privato: mai inviato (clicca per condividere)";
            t[(int)TextKey.GridHintShareGlobalOff] = "Condivisione globale disattivata: nessun invio";
            t[(int)TextKey.GridHintShareInfo] = "Visualizza l'accordo di condivisione e la guida privacy";
            t[(int)TextKey.GridRandomOff] = "CASUALE: NO";
            t[(int)TextKey.GridRandomStartup] = "CASUALE: AVVIO";
            t[(int)TextKey.GridRandomPerLevel] = "CASUALE: LIVELLO";
            t[(int)TextKey.GridHintRandomOff] = "Chef casuale disattivato (clicca per cambiare modalità)";
            t[(int)TextKey.GridHintRandomStartup] = "Chef casuale a ogni avvio del gioco (clicca per cambiare)";
            t[(int)TextKey.GridHintRandomPerLevel] = "Chef casuale a ogni nuovo livello (clicca per cambiare)";
            t[(int)TextKey.GridHintRandomRoll] = "Estrai subito uno chef casuale";

            t[(int)TextKey.LobbyChangeChef] = "CAMBIA CHEF";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Selezione chef";
            t[(int)TextKey.ConfigGroupNetwork] = "Rete";
            t[(int)TextKey.ConfigGridEnabledName] = "Griglia chef";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Mostra pannelli orizzontali indipendenti con griglia scorrevole degli chef. Disattiva per usare il carosello originale.";
            t[(int)TextKey.ConfigGridDensityName] = "Densità griglia giocatore singolo";
            t[(int)TextKey.ConfigGridDensityDesc] = "Regola la dimensione dei ritratti nella selezione dello chef in singolo. Con ritratti più grandi si vedono meno chef per pagina.";
            t[(int)TextKey.ConfigGridDensitySpacious] = "Ampia (6×4)";
            t[(int)TextKey.ConfigGridDensityCozy] = "Comoda (7×5)";
            t[(int)TextKey.ConfigGridDensityStandard] = "Standard (9×6)";
            t[(int)TextKey.ConfigRandomChefName] = "Chef casuale";
            t[(int)TextKey.ConfigRandomChefDesc] = "Sceglie automaticamente uno chef disponibile a caso (evita duplicati in locale, mantiene i cappelli): Disattivato, all'avvio o a ogni livello.";
            t[(int)TextKey.ConfigRandomChefOff] = "Disattivato";
            t[(int)TextKey.ConfigRandomChefStartup] = "All'avvio";
            t[(int)TextKey.ConfigRandomChefPerLevel] = "Ogni livello";
            t[(int)TextKey.ConfigShareAppearancesName] = "Condividi pacchetti aspetto";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Invia automaticamente chef e cappelli personalizzati pubblici agli altri giocatori nella stanza. Disattiva per bloccare l'invio (gli elementi PRIVATE non vengono mai inviati).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Velocità massima invio (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Limite complessivo di invio per la condivisione degli aspetti in KiB/s (32–8192). Ha effetto dalla prossima stanza.";
            t[(int)TextKey.ConsentTitle] = "Mostra chef personalizzati";
            t[(int)TextKey.ConsentTermsHeading] = "I compagni possono vedere i miei chef personalizzati?";
            t[(int)TextKey.ConsentTermsBody] = "Se attivo, i compagni vedono i tuoi chef e cappelli personalizzati anche senza averli installati (solo visualizzazione, mai aggiunti alla loro lista).\nSe hanno già lo stesso file li vedranno comunque anche da spento. Gli elementi Privati non vengono mai inviati.";
            t[(int)TextKey.ConsentGuideHeading] = "Dove cambiarlo o renderlo privato";
            t[(int)TextKey.ConsentGuideBody] = "1. Interruttore globale: clicca su Condiv. in alto nella schermata Selezione chef.\n2. Nascondi uno chef: scegli uno chef personalizzato e clicca su Pers. · Pubblico/Privato.\n3. Nascondi un cappello: scegli un cappello personalizzato e clicca sul lucchetto a destra.";
            t[(int)TextKey.ConsentToggleTitle] = "Mostra i miei chef e cappelli personalizzati ai compagni";
            t[(int)TextKey.ConsentToggleDescOff] = "Spento: chi non lo ha vede uno chef ufficiale (modificabile in alto nella selezione chef)";
            t[(int)TextKey.ConsentToggleDescOn] = "Acceso: i compagni vedono i tuoi chef e cappelli pubblici (modificabile in alto nella selezione chef)";
            t[(int)TextKey.ConsentConfirmOff] = "Conferma (resta spento)";
            t[(int)TextKey.ConsentConfirmOn] = "Conferma e attiva";
            return t;
        }

        private static string[] BuildGerman()
        {
            string[] t = NewTable();
            t[(int)TextKey.DialogDefaultInvalid] = "Ungültiger Standard-Koch";
            t[(int)TextKey.DialogMissingInfo] = "INFO-Datei fehlt: {0}";
            t[(int)TextKey.DialogMissingTexture] = "Haupttextur fehlt: {0}";
            t[(int)TextKey.DialogNameConflict] = "Namenskonflikt: {0}, {1}";
            t[(int)TextKey.DialogHatInvalid] = "Ungültiger Hut: {0}";
            t[(int)TextKey.ShareDecodedLimit] = "{0} kann nicht geteilt werden. Modelle und Texturen überschreiten {1} MiB.";
            t[(int)TextKey.ShareTransferLimit] = "{0} kann nicht geteilt werden. Das Paket überschreitet {1} MiB.";
            t[(int)TextKey.ShareProtocolV1Limit] = "{0} ist für ältere Versionen zu groß. Teammitglieder können die Mod aktualisieren oder das Aussehen lokal installieren.";
            t[(int)TextKey.MigrationTitle] = "Köche übernehmen";
            t[(int)TextKey.MigrationPrompt] = "{0}   {1}\nKöche, Hüte und Einstellungen aus diesem Ordner übernehmen? Die alten Dateien werden nach BepInEx/plugin-backups verschoben.";
            t[(int)TextKey.MigrationAccept] = "Übernehmen";
            t[(int)TextKey.MigrationNext] = "Weiter";
            t[(int)TextKey.MigrationLater] = "Später";
            t[(int)TextKey.MigrationProgress] = "Köche und Hüte werden kopiert. Bitte lass das Spiel geöffnet.";
            t[(int)TextKey.MigrationDone] = "Übernahme abgeschlossen. Die alten Dateien liegen in BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationFailed] = "Übernahme fehlgeschlagen. Prüfe die aktuelle Kochliste und die Dateiberechtigungen und starte das Spiel neu.";

            t[(int)TextKey.GridTitle] = "KÖCHE · {0}";
            t[(int)TextKey.GridBack] = "ZURÜCK P1";
            t[(int)TextKey.EditList] = "Bearbeiten";
            t[(int)TextKey.EditActive] = "Aktiv";
            t[(int)TextKey.EditInactive] = "Inaktiv";
            t[(int)TextKey.EditFirst] = "Nach vorn";
            t[(int)TextKey.EditLobby] = "Lobby-Wechsel";
            t[(int)TextKey.EditReload] = "Neu laden";
            t[(int)TextKey.EditError] = "Speichern fehlgeschlagen";
            t[(int)TextKey.EditChanged] = "Datei geändert";
            t[(int)TextKey.EditSaved] = "Gespeichert";
            t[(int)TextKey.EditKeep] = "Einen freigeschalteten offiziellen Koch behalten";
            t[(int)TextKey.EditPreview] = "Kochvorschau";
            t[(int)TextKey.EditHover] = "Porträt zum Auswählen anklicken";
            t[(int)TextKey.EditDrag] = "Zum Sortieren ziehen";
            t[(int)TextKey.EditDefault] = "Standard";
            t[(int)TextKey.EditEnable] = "Koch aktivieren";
            t[(int)TextKey.EditDisable] = "Koch deaktivieren";
            t[(int)TextKey.EditEarlier] = "Vor";
            t[(int)TextKey.EditLater] = "Zurück";
            t[(int)TextKey.EditInactiveHint] = "Zum Ändern von Reihenfolge und Hut aktivieren";
            t[(int)TextKey.EditReadError] = "Lesen fehlgeschlagen";
            t[(int)TextKey.EditApplyError] = "Gespeichert, Aktualisierung fehlgeschlagen";
            t[(int)TextKey.GridPlayerReady] = "P{0} BEREIT";
            t[(int)TextKey.GridPlayerSelecting] = "P{0} AUSWAHL";
            t[(int)TextKey.GridLocked] = "GESPERRT";
            t[(int)TextKey.GridNoAvailableChefs] = "KEINE KÖCHE VERFÜGBAR";
            t[(int)TextKey.GridPreviewFailed] = "FEHLER";
            t[(int)TextKey.GridPreviewLoading] = "LADEN…";
            t[(int)TextKey.GridKindOriginal] = "ORIGINAL";
            t[(int)TextKey.GridKindCustom] = "BENUTZERDEF.";
            t[(int)TextKey.GridHatDefault] = "STANDARD-HUT";
            t[(int)TextKey.GridHatNone] = "KEIN HUT";
            t[(int)TextKey.GridHatFancy] = "KOCHMÜTZE";
            t[(int)TextKey.GridHatSanta] = "WEIHNACHTSM.";
            t[(int)TextKey.GridHatBaseballcap] = "BASEBALLCAP";
            t[(int)TextKey.GridHintCycleHat] = "{0} zum Hutwechsel";
            t[(int)TextKey.GridAcceptUnavailable] = "NICHT VERF.";
            t[(int)TextKey.GridAcceptEdit] = "ÄNDERN";
            t[(int)TextKey.GridAcceptReady] = "BEREIT";
            t[(int)TextKey.GridTeamReady] = "{0} / {1} BEREIT";
            t[(int)TextKey.GridShareOn] = "TEILEN: AN";
            t[(int)TextKey.GridShareOff] = "TEILEN: AUS";
            t[(int)TextKey.GridChefPublic] = "EIGEN · ÖFFENTL.";
            t[(int)TextKey.GridChefPrivate] = "EIGEN · PRIVAT";
            t[(int)TextKey.GridHintChefPublic] = "Öffentlich: in Lobby geteilt (Klick für Privat)";
            t[(int)TextKey.GridHintChefPrivate] = "Privat: wird nie hochgeladen (Klick zum Teilen)";
            t[(int)TextKey.GridHintHatPublic] = "Hut öffentlich: in Lobby geteilt (Klick für Privat)";
            t[(int)TextKey.GridHintHatPrivate] = "Hut privat: wird nie hochgeladen (Klick zum Teilen)";
            t[(int)TextKey.GridHintShareGlobalOff] = "Globales Teilen aus: keine Pakete werden gesendet";
            t[(int)TextKey.GridHintShareInfo] = "Hinweis zum Teilen und Datenschutz anzeigen";
            t[(int)TextKey.GridRandomOff] = "ZUFALL: AUS";
            t[(int)TextKey.GridRandomStartup] = "ZUFALL: START";
            t[(int)TextKey.GridRandomPerLevel] = "ZUFALL: LEVEL";
            t[(int)TextKey.GridHintRandomOff] = "Zufälliger Koch aus (Klick zum Umschalten)";
            t[(int)TextKey.GridHintRandomStartup] = "Zufälliger Koch bei jedem Spielstart (Klick zum Wechseln)";
            t[(int)TextKey.GridHintRandomPerLevel] = "Zufälliger Koch bei jedem neuen Level (Klick zum Wechseln)";
            t[(int)TextKey.GridHintRandomRoll] = "Jetzt einen zufälligen Koch wählen";

            t[(int)TextKey.LobbyChangeChef] = "KOCH WECHSELN";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Kochauswahl";
            t[(int)TextKey.ConfigGroupNetwork] = "Netzwerk";
            t[(int)TextKey.ConfigGridEnabledName] = "Koch-Raster";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Zeigt unabhängige horizontale Spielerfelder mit scrollbarem Koch-Raster. Deaktivieren für das ursprüngliche Karussell.";
            t[(int)TextKey.ConfigGridDensityName] = "Einzelspieler-Rasterdichte";
            t[(int)TextKey.ConfigGridDensityDesc] = "Passe die Porträtgröße bei der Kochauswahl im Einzelspieler-Modus an. Bei größeren Porträts sind weniger Köche pro Seite zu sehen.";
            t[(int)TextKey.ConfigGridDensitySpacious] = "Weit (6×4)";
            t[(int)TextKey.ConfigGridDensityCozy] = "Komfortabel (7×5)";
            t[(int)TextKey.ConfigGridDensityStandard] = "Standard (9×6)";
            t[(int)TextKey.ConfigRandomChefName] = "Zufälliger Koch";
            t[(int)TextKey.ConfigRandomChefDesc] = "Wählt automatisch einen zufälligen verfügbaren Koch (vermeidet lokale Duplikate, behält Hüte): Aus, bei Spielstart oder bei jedem Level.";
            t[(int)TextKey.ConfigRandomChefOff] = "Aus";
            t[(int)TextKey.ConfigRandomChefStartup] = "Bei Spielstart";
            t[(int)TextKey.ConfigRandomChefPerLevel] = "Jedes Level";
            t[(int)TextKey.ConfigShareAppearancesName] = "Look-Pakete teilen";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Lädt öffentliche benutzerdefinierte Köche und Hüte automatisch für Mitspieler hoch. Deaktivieren, um Uploads zu sperren (PRIVATE-Einträge werden nie hochgeladen).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Max. Upload-Rate (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Gemeinsames Upload-Limit für geteilte Looks in KiB/s (32–8192). Wird ab der nächsten Raum-Sitzung wirksam.";
            t[(int)TextKey.ConsentTitle] = "Eigene Köche anzeigen";
            t[(int)TextKey.ConsentTermsHeading] = "Können Mitspieler meine eigenen Köche sehen?";
            t[(int)TextKey.ConsentTermsBody] = "Wenn AN, sehen Mitspieler deine eigenen Köche und Hüte auch ohne eigene Installation (nur Anzeige, wird nicht ihrer Liste hinzugefügt).\nWer denselben Mod bereits hat, sieht ihn auch bei AUS. Als Privat markierte Dinge werden nie geteilt.";
            t[(int)TextKey.ConsentGuideHeading] = "Wo du das jederzeit ändern kannst";
            t[(int)TextKey.ConsentGuideBody] = "1. Hauptschalter: Oben in der Kochauswahl auf „Teilen“ klicken.\n2. Einzelnen Koch verbergen: Eigenen Koch wählen und „Eigen · Öffentl./Privat“ klicken.\n3. Einzelnen Hut verbergen: Eigenen Hut wählen und rechts auf das Schloss klicken.";
            t[(int)TextKey.ConsentToggleTitle] = "Mitspielern meine eigenen Köche und Hüte online zeigen";
            t[(int)TextKey.ConsentToggleDescOff] = "AUS: Mitspieler ohne den Mod sehen einen Original-Koch (oben in der Kochauswahl änderbar)";
            t[(int)TextKey.ConsentToggleDescOn] = "AN: Mitspieler sehen deine öffentlichen Köche und Hüte (oben in der Kochauswahl änderbar)";
            t[(int)TextKey.ConsentConfirmOff] = "Bestätigen (AUS lassen)";
            t[(int)TextKey.ConsentConfirmOn] = "Bestätigen & einschalten";
            return t;
        }

        private static string[] BuildSpanish()
        {
            string[] t = NewTable();
            t[(int)TextKey.DialogDefaultInvalid] = "Chef predeterminado no válido";
            t[(int)TextKey.DialogMissingInfo] = "Falta el archivo INFO: {0}";
            t[(int)TextKey.DialogMissingTexture] = "Falta la textura principal: {0}";
            t[(int)TextKey.DialogNameConflict] = "Conflicto de nombres: {0}, {1}";
            t[(int)TextKey.DialogHatInvalid] = "Sombrero no válido: {0}";
            t[(int)TextKey.ShareDecodedLimit] = "No se puede compartir {0}. Los modelos y las texturas superan {1} MiB.";
            t[(int)TextKey.ShareTransferLimit] = "No se puede compartir {0}. El paquete supera {1} MiB.";
            t[(int)TextKey.ShareProtocolV1Limit] = "{0} supera el límite de las versiones anteriores. Tus compañeros pueden actualizar el mod o instalar la apariencia localmente.";
            t[(int)TextKey.MigrationTitle] = "Migrar chefs";
            t[(int)TextKey.MigrationPrompt] = "{0}   {1}\n¿Quieres migrar los chefs, gorros y ajustes de esta carpeta? Los archivos originales se moverán a BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationAccept] = "Migrar";
            t[(int)TextKey.MigrationNext] = "Siguiente";
            t[(int)TextKey.MigrationLater] = "Más tarde";
            t[(int)TextKey.MigrationProgress] = "Migrando chefs y gorros. No cierres el juego.";
            t[(int)TextKey.MigrationDone] = "Migración completada. Los archivos originales están en BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationFailed] = "No se completó la migración. Comprueba la lista actual y los permisos de los archivos antes de reiniciar el juego.";

            t[(int)TextKey.GridTitle] = "CHEFS · {0}";
            t[(int)TextKey.GridBack] = "ATRÁS P1";
            t[(int)TextKey.EditList] = "Editar";
            t[(int)TextKey.EditActive] = "Activos";
            t[(int)TextKey.EditInactive] = "Inactivos";
            t[(int)TextKey.EditFirst] = "Primero";
            t[(int)TextKey.EditLobby] = "Cambio en sala";
            t[(int)TextKey.EditReload] = "Recargar";
            t[(int)TextKey.EditError] = "Error al guardar";
            t[(int)TextKey.EditChanged] = "Archivo modificado";
            t[(int)TextKey.EditSaved] = "Guardado";
            t[(int)TextKey.EditKeep] = "Conserva un chef oficial desbloqueado";
            t[(int)TextKey.EditPreview] = "Vista previa";
            t[(int)TextKey.EditHover] = "Haz clic en un retrato para elegir";
            t[(int)TextKey.EditDrag] = "Arrastra para ordenar";
            t[(int)TextKey.EditDefault] = "Inicial";
            t[(int)TextKey.EditEnable] = "Activar chef";
            t[(int)TextKey.EditDisable] = "Desactivar chef";
            t[(int)TextKey.EditEarlier] = "Adelantar";
            t[(int)TextKey.EditLater] = "Atrasar";
            t[(int)TextKey.EditInactiveHint] = "Activa el chef para cambiar el orden y el gorro";
            t[(int)TextKey.EditReadError] = "Error de lectura";
            t[(int)TextKey.EditApplyError] = "Guardado, error al actualizar";
            t[(int)TextKey.GridPlayerReady] = "P{0} LISTO";
            t[(int)TextKey.GridPlayerSelecting] = "P{0} ELIGIENDO";
            t[(int)TextKey.GridLocked] = "BLOQUEADO";
            t[(int)TextKey.GridNoAvailableChefs] = "NO HAY CHEFS DISPONIBLES";
            t[(int)TextKey.GridPreviewFailed] = "ERROR";
            t[(int)TextKey.GridPreviewLoading] = "CARGANDO…";
            t[(int)TextKey.GridKindOriginal] = "OFICIAL";
            t[(int)TextKey.GridKindCustom] = "PERSONALIZADO";
            t[(int)TextKey.GridHatDefault] = "SOMBRERO BASE";
            t[(int)TextKey.GridHatNone] = "SIN SOMBRERO";
            t[(int)TextKey.GridHatFancy] = "GORRO CHEF";
            t[(int)TextKey.GridHatSanta] = "PAPÁ NOEL";
            t[(int)TextKey.GridHatBaseballcap] = "GORRA";
            t[(int)TextKey.GridHintCycleHat] = "Pulsa {0} para cambiar";
            t[(int)TextKey.GridAcceptUnavailable] = "NO DISP.";
            t[(int)TextKey.GridAcceptEdit] = "EDITAR";
            t[(int)TextKey.GridAcceptReady] = "LISTO";
            t[(int)TextKey.GridTeamReady] = "{0} / {1} LISTOS";
            t[(int)TextKey.GridShareOn] = "COMPARTIR: SÍ";
            t[(int)TextKey.GridShareOff] = "COMPARTIR: NO";
            t[(int)TextKey.GridChefPublic] = "PERS. · PÚBLICO";
            t[(int)TextKey.GridChefPrivate] = "PERS. · PRIVADO";
            t[(int)TextKey.GridHintChefPublic] = "Público: se comparte en la sala (clic para privado)";
            t[(int)TextKey.GridHintChefPrivate] = "Privado: no se sube a otros (clic para compartir)";
            t[(int)TextKey.GridHintHatPublic] = "Sombrero público: compartido (clic para privado)";
            t[(int)TextKey.GridHintHatPrivate] = "Sombrero privado: no se sube (clic para compartir)";
            t[(int)TextKey.GridHintShareGlobalOff] = "Compartir desactivado: no se enviarán paquetes";
            t[(int)TextKey.GridHintShareInfo] = "Ver acuerdo de envío y guía de privacidad";
            t[(int)TextKey.GridRandomOff] = "ALEAT.: NO";
            t[(int)TextKey.GridRandomStartup] = "ALEAT.: INICIO";
            t[(int)TextKey.GridRandomPerLevel] = "ALEAT.: NIVEL";
            t[(int)TextKey.GridHintRandomOff] = "Chef aleatorio desactivado (clic para cambiar modo)";
            t[(int)TextKey.GridHintRandomStartup] = "Chef aleatorio al iniciar el juego (clic para cambiar)";
            t[(int)TextKey.GridHintRandomPerLevel] = "Chef aleatorio en cada nuevo nivel (clic para cambiar)";
            t[(int)TextKey.GridHintRandomRoll] = "Elegir un chef aleatorio ahora";

            t[(int)TextKey.LobbyChangeChef] = "CAMBIAR CHEF";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Selección de chef";
            t[(int)TextKey.ConfigGroupNetwork] = "Red";
            t[(int)TextKey.ConfigGridEnabledName] = "Cuadrícula de chefs";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Muestra paneles horizontales independientes con cuadrícula desplazable de chefs. Desactívalo para usar el carrusel original.";
            t[(int)TextKey.ConfigGridDensityName] = "Densidad de cuadrícula (1 jugador)";
            t[(int)TextKey.ConfigGridDensityDesc] = "Ajusta el tamaño de los retratos al elegir chef en solitario. Cuanto más grandes sean, menos chefs verás por página.";
            t[(int)TextKey.ConfigGridDensitySpacious] = "Amplia (6×4)";
            t[(int)TextKey.ConfigGridDensityCozy] = "Cómoda (7×5)";
            t[(int)TextKey.ConfigGridDensityStandard] = "Estándar (9×6)";
            t[(int)TextKey.ConfigRandomChefName] = "Chef aleatorio";
            t[(int)TextKey.ConfigRandomChefDesc] = "Elige automáticamente un chef disponible al azar (evita duplicados locales y conserva sombreros): Desactivado, al iniciar o cada nivel.";
            t[(int)TextKey.ConfigRandomChefOff] = "Desactivado";
            t[(int)TextKey.ConfigRandomChefStartup] = "Al iniciar";
            t[(int)TextKey.ConfigRandomChefPerLevel] = "Cada nivel";
            t[(int)TextKey.ConfigShareAppearancesName] = "Compartir paquetes de aspecto";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Envía automáticamente chefs y sombreros personalizados públicos a la sala. Desactívalo para no subir archivos (los marcados como PRIVATE nunca se suben).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Velocidad máx. de subida (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Límite compartido de subida de aspectos en KiB/s (32–8192). Se aplica en la siguiente sesión de sala.";
            t[(int)TextKey.ConsentTitle] = "Mostrar chefs personalizados";
            t[(int)TextKey.ConsentTermsHeading] = "¿Pueden ver mis compañeros mis chefs personalizados?";
            t[(int)TextKey.ConsentTermsBody] = "Si está activado, tus compañeros verán tus chefs y sombreros personalizados aunque no los tengan instalados (solo visual, nunca se añade a su lista).\nSi ya tienen el mismo instalado, lo verán incluso desactivado. Lo marcado como Privado nunca se comparte.";
            t[(int)TextKey.ConsentGuideHeading] = "Dónde cambiarlo o hacerlo privado";
            t[(int)TextKey.ConsentGuideBody] = "1. Botón general: pulsa Compartir arriba en la pantalla Selección de chef.\n2. Ocultar un chef: elige un chef personalizado y pulsa Pers. · Público/Privado.\n3. Ocultar un sombrero: elige un sombrero personalizado y pulsa el candado a la derecha.";
            t[(int)TextKey.ConsentToggleTitle] = "Dejar que mis compañeros vean mis chefs y sombreros en línea";
            t[(int)TextKey.ConsentToggleDescOff] = "Desactivado: quienes no lo tengan verán un chef oficial (cámbialo arriba en Selección de chef)";
            t[(int)TextKey.ConsentToggleDescOn] = "Activado: tus compañeros verán tus chefs y sombreros públicos (cámbialo arriba en Selección de chef)";
            t[(int)TextKey.ConsentConfirmOff] = "Confirmar (dejar desactivado)";
            t[(int)TextKey.ConsentConfirmOn] = "Confirmar y activar";
            return t;
        }

        private static string[] BuildRussian()
        {
            string[] t = NewTable();
            t[(int)TextKey.DialogDefaultInvalid] = "Недопустимый шеф по умолчанию";
            t[(int)TextKey.DialogMissingInfo] = "Отсутствует файл INFO: {0}";
            t[(int)TextKey.DialogMissingTexture] = "Отсутствует основная текстура: {0}";
            t[(int)TextKey.DialogNameConflict] = "Конфликт имён: {0}, {1}";
            t[(int)TextKey.DialogHatInvalid] = "Недопустимая шляпа: {0}";
            t[(int)TextKey.ShareDecodedLimit] = "Не удалось отправить {0}. Модели и текстуры занимают более {1} МиБ.";
            t[(int)TextKey.ShareTransferLimit] = "Не удалось отправить {0}. Размер пакета превышает {1} МиБ.";
            t[(int)TextKey.ShareProtocolV1Limit] = "{0} превышает лимит старых версий. Другие игроки могут обновить мод или установить этот облик локально.";
            t[(int)TextKey.MigrationTitle] = "Перенос поваров";
            t[(int)TextKey.MigrationPrompt] = "{0}   {1}\nПеренести поваров, головные уборы и настройки из этой папки? Исходные файлы переместятся в BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationAccept] = "Перенести";
            t[(int)TextKey.MigrationNext] = "Далее";
            t[(int)TextKey.MigrationLater] = "Позже";
            t[(int)TextKey.MigrationProgress] = "Идёт перенос поваров и головных уборов. Не закрывайте игру.";
            t[(int)TextKey.MigrationDone] = "Перенос завершён. Исходные файлы находятся в BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationFailed] = "Перенос не завершён. Проверьте текущий список поваров и права доступа к файлам, затем перезапустите игру.";

            t[(int)TextKey.GridTitle] = "ШЕФЫ · {0}";
            t[(int)TextKey.GridBack] = "НАЗАД P1";
            t[(int)TextKey.EditList] = "Изменить";
            t[(int)TextKey.EditActive] = "Включены";
            t[(int)TextKey.EditInactive] = "Отключены";
            t[(int)TextKey.EditFirst] = "В начало";
            t[(int)TextKey.EditLobby] = "Смена в лобби";
            t[(int)TextKey.EditReload] = "Обновить";
            t[(int)TextKey.EditError] = "Ошибка записи";
            t[(int)TextKey.EditChanged] = "Файл изменён";
            t[(int)TextKey.EditSaved] = "Сохранено";
            t[(int)TextKey.EditKeep] = "Оставьте одного открытого официального повара";
            t[(int)TextKey.EditPreview] = "Просмотр повара";
            t[(int)TextKey.EditHover] = "Нажмите на портрет для выбора";
            t[(int)TextKey.EditDrag] = "Перетащите для сортировки";
            t[(int)TextKey.EditDefault] = "Основной";
            t[(int)TextKey.EditEnable] = "Включить повара";
            t[(int)TextKey.EditDisable] = "Отключить повара";
            t[(int)TextKey.EditEarlier] = "Выше";
            t[(int)TextKey.EditLater] = "Ниже";
            t[(int)TextKey.EditInactiveHint] = "Включите повара, чтобы изменить порядок и шляпу";
            t[(int)TextKey.EditReadError] = "Ошибка чтения";
            t[(int)TextKey.EditApplyError] = "Сохранено, ошибка обновления";
            t[(int)TextKey.GridPlayerReady] = "P{0} ГОТОВ";
            t[(int)TextKey.GridPlayerSelecting] = "P{0} ВЫБОР";
            t[(int)TextKey.GridLocked] = "ЗАКРЫТ";
            t[(int)TextKey.GridNoAvailableChefs] = "НЕТ ДОСТУПНЫХ ШЕФОВ";
            t[(int)TextKey.GridPreviewFailed] = "ОШИБКА";
            t[(int)TextKey.GridPreviewLoading] = "ЗАГРУЗКА…";
            t[(int)TextKey.GridKindOriginal] = "ОРИГИНАЛ";
            t[(int)TextKey.GridKindCustom] = "ПОЛЬЗОВАТ.";
            t[(int)TextKey.GridHatDefault] = "ПО УМОЛЧАНИЮ";
            t[(int)TextKey.GridHatNone] = "БЕЗ ШЛЯПЫ";
            t[(int)TextKey.GridHatFancy] = "КОЛПАК";
            t[(int)TextKey.GridHatSanta] = "САНТА";
            t[(int)TextKey.GridHatBaseballcap] = "КЕПКА";
            t[(int)TextKey.GridHintCycleHat] = "{0} — сменить шляпу";
            t[(int)TextKey.GridAcceptUnavailable] = "НЕДОСТУПНО";
            t[(int)TextKey.GridAcceptEdit] = "ИЗМЕНИТЬ";
            t[(int)TextKey.GridAcceptReady] = "ГОТОВ";
            t[(int)TextKey.GridTeamReady] = "ГОТОВЫ {0} / {1}";
            t[(int)TextKey.GridShareOn] = "ОБМЕН: ВКЛ";
            t[(int)TextKey.GridShareOff] = "ОБМЕН: ВЫКЛ";
            t[(int)TextKey.GridChefPublic] = "СВОЙ · ОБЩИЙ";
            t[(int)TextKey.GridChefPrivate] = "СВОЙ · ЛИЧНЫЙ";
            t[(int)TextKey.GridHintChefPublic] = "Общий: передаётся в комнате (нажмите для личного)";
            t[(int)TextKey.GridHintChefPrivate] = "Личный: не отправляется другим (нажмите для общего)";
            t[(int)TextKey.GridHintHatPublic] = "Шляпа общая: передаётся в комнате (нажмите для личной)";
            t[(int)TextKey.GridHintHatPrivate] = "Шляпа личная: не отправляется другим (нажмите для общей)";
            t[(int)TextKey.GridHintShareGlobalOff] = "Глобальный обмен выкл.: файлы не отправляются";
            t[(int)TextKey.GridHintShareInfo] = "Открыть соглашение об обмене и справку";
            t[(int)TextKey.GridRandomOff] = "СЛУЧ.: ВЫКЛ";
            t[(int)TextKey.GridRandomStartup] = "СЛУЧ.: ЗАПУСК";
            t[(int)TextKey.GridRandomPerLevel] = "СЛУЧ.: УРОВЕНЬ";
            t[(int)TextKey.GridHintRandomOff] = "Случайный шеф выкл. (нажмите, чтобы сменить режим)";
            t[(int)TextKey.GridHintRandomStartup] = "Случайный шеф при каждом запуске игры (нажмите для смены)";
            t[(int)TextKey.GridHintRandomPerLevel] = "Случайный шеф на каждом новом уровне (нажмите для смены)";
            t[(int)TextKey.GridHintRandomRoll] = "Выбрать случайного шефа прямо сейчас";

            t[(int)TextKey.LobbyChangeChef] = "СМЕНИТЬ ШЕФА";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Выбор шефа";
            t[(int)TextKey.ConfigGroupNetwork] = "Сеть";
            t[(int)TextKey.ConfigGridEnabledName] = "Сетка шефов";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Показывает отдельные горизонтальные панели игроков с прокручиваемой сеткой шефов. Отключите, чтобы вернуть исходную карусель.";
            t[(int)TextKey.ConfigGridDensityName] = "Плотность сетки (1 игрок)";
            t[(int)TextKey.ConfigGridDensityDesc] = "Выберите размер портретов при выборе повара в одиночной игре. Чем крупнее портреты, тем меньше поваров на странице.";
            t[(int)TextKey.ConfigGridDensitySpacious] = "Просторная (6×4)";
            t[(int)TextKey.ConfigGridDensityCozy] = "Удобная (7×5)";
            t[(int)TextKey.ConfigGridDensityStandard] = "Стандартная (9×6)";
            t[(int)TextKey.ConfigRandomChefName] = "Случайный шеф";
            t[(int)TextKey.ConfigRandomChefDesc] = "Автоматически выбирает случайного доступного шефа (без повторов локально, сохраняя шляпы): выкл., при запуске или каждый уровень.";
            t[(int)TextKey.ConfigRandomChefOff] = "Выкл.";
            t[(int)TextKey.ConfigRandomChefStartup] = "При запуске";
            t[(int)TextKey.ConfigRandomChefPerLevel] = "Каждый уровень";
            t[(int)TextKey.ConfigShareAppearancesName] = "Обмен пакетами обликов";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Автоматически отправляет общие пользовательские облики и шляпы участникам комнаты. Отключите, чтобы запретить отдачу (пункты PRIVATE никогда не отправляются).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Макс. скорость отдачи (КиБ/с)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Общий лимит отдачи при обмене обликами в КиБ/с (32–8192). Вступает в силу со следующей игровой комнаты.";
            t[(int)TextKey.ConsentTitle] = "Показ своих шефов в сети";
            t[(int)TextKey.ConsentTermsHeading] = "Увидят ли друзья моих пользовательских шефов?";
            t[(int)TextKey.ConsentTermsBody] = "Если включено, друзья увидят ваших шефов и шляпы, даже если не ставили их (только показ, в их список они не добавятся).\nЕсли у друга уже стоит такой же, он увидит его и при выключенном обмене. Личные элементы не показываются другим.";
            t[(int)TextKey.ConsentGuideHeading] = "Где это можно изменить в любой момент";
            t[(int)TextKey.ConsentGuideBody] = "1. Общий переключатель: нажмите «Обмен» сверху на экране выбора шефа.\n2. Скрыть шефа: выберите своего шефа и нажмите «Свой · Общий/Личный».\n3. Скрыть шляпу: выберите свою шляпу и нажмите на значок замка справа.";
            t[(int)TextKey.ConsentToggleTitle] = "Показывать друзьям в сети моих шефов и шляпы";
            t[(int)TextKey.ConsentToggleDescOff] = "Выключено: друзья без этого мода увидят обычного шефа (можно изменить сверху в выборе шефа)";
            t[(int)TextKey.ConsentToggleDescOn] = "Включено: друзья увидят ваших общих шефов и шляпы (можно изменить сверху в выборе шефа)";
            t[(int)TextKey.ConsentConfirmOff] = "Подтвердить (оставить выкл.)";
            t[(int)TextKey.ConsentConfirmOn] = "Подтвердить и включить";
            return t;
        }

        private static string[] BuildPolish()
        {
            string[] t = NewTable();
            t[(int)TextKey.DialogDefaultInvalid] = "Nieprawidłowy domyślny szef";
            t[(int)TextKey.DialogMissingInfo] = "Brak pliku INFO: {0}";
            t[(int)TextKey.DialogMissingTexture] = "Brak głównej tekstury: {0}";
            t[(int)TextKey.DialogNameConflict] = "Konflikt nazw: {0}, {1}";
            t[(int)TextKey.DialogHatInvalid] = "Nieprawidłowe nakrycie głowy: {0}";
            t[(int)TextKey.ShareDecodedLimit] = "Nie można udostępnić {0}. Modele i tekstury przekraczają łącznie {1} MiB.";
            t[(int)TextKey.ShareTransferLimit] = "Nie można udostępnić {0}. Pakiet przekracza {1} MiB.";
            t[(int)TextKey.ShareProtocolV1Limit] = "{0} przekracza limity starszych wersji. Inni gracze mogą zaktualizować mod lub zainstalować ten wygląd lokalnie.";
            t[(int)TextKey.MigrationTitle] = "Przenieś kucharzy";
            t[(int)TextKey.MigrationPrompt] = "{0}   {1}\nPrzenieść kucharzy, czapki i ustawienia z tego folderu? Oryginalne pliki trafią do BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationAccept] = "Przenieś";
            t[(int)TextKey.MigrationNext] = "Dalej";
            t[(int)TextKey.MigrationLater] = "Później";
            t[(int)TextKey.MigrationProgress] = "Trwa przenoszenie kucharzy i czapek. Nie zamykaj gry.";
            t[(int)TextKey.MigrationDone] = "Przenoszenie zakończone. Oryginalne pliki znajdują się w BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationFailed] = "Nie udało się zakończyć przenoszenia. Sprawdź bieżącą listę kucharzy i uprawnienia do plików, a następnie uruchom grę ponownie.";

            t[(int)TextKey.GridTitle] = "SZEFOWIE · {0}";
            t[(int)TextKey.GridBack] = "WRÓĆ P1";
            t[(int)TextKey.EditList] = "Edytuj";
            t[(int)TextKey.EditActive] = "Aktywni";
            t[(int)TextKey.EditInactive] = "Nieaktywni";
            t[(int)TextKey.EditFirst] = "Na początek";
            t[(int)TextKey.EditLobby] = "Zmiana w lobby";
            t[(int)TextKey.EditReload] = "Odśwież";
            t[(int)TextKey.EditError] = "Błąd zapisu";
            t[(int)TextKey.EditChanged] = "Plik zmieniony";
            t[(int)TextKey.EditSaved] = "Zapisano";
            t[(int)TextKey.EditKeep] = "Zostaw jednego odblokowanego oficjalnego kucharza";
            t[(int)TextKey.EditPreview] = "Podgląd kucharza";
            t[(int)TextKey.EditHover] = "Kliknij portret, aby wybrać";
            t[(int)TextKey.EditDrag] = "Przeciągnij, aby zmienić kolejność";
            t[(int)TextKey.EditDefault] = "Domyślny";
            t[(int)TextKey.EditEnable] = "Włącz kucharza";
            t[(int)TextKey.EditDisable] = "Wyłącz kucharza";
            t[(int)TextKey.EditEarlier] = "Wcześniej";
            t[(int)TextKey.EditLater] = "Później";
            t[(int)TextKey.EditInactiveHint] = "Włącz kucharza, aby zmienić kolejność i czapkę";
            t[(int)TextKey.EditReadError] = "Błąd odczytu";
            t[(int)TextKey.EditApplyError] = "Zapisano, błąd odświeżania";
            t[(int)TextKey.GridPlayerReady] = "P{0} GOTOWY";
            t[(int)TextKey.GridPlayerSelecting] = "P{0} WYBIERA";
            t[(int)TextKey.GridLocked] = "ZABLOK.";
            t[(int)TextKey.GridNoAvailableChefs] = "BRAK DOSTĘPNYCH SZEFÓW";
            t[(int)TextKey.GridPreviewFailed] = "BŁĄD";
            t[(int)TextKey.GridPreviewLoading] = "ŁADOWANIE…";
            t[(int)TextKey.GridKindOriginal] = "ORYGINALNY";
            t[(int)TextKey.GridKindCustom] = "WŁASNY";
            t[(int)TextKey.GridHatDefault] = "DOMYŚLNA";
            t[(int)TextKey.GridHatNone] = "BEZ CZAPKI";
            t[(int)TextKey.GridHatFancy] = "CZAPKA SZEFA";
            t[(int)TextKey.GridHatSanta] = "MIKOŁAJ";
            t[(int)TextKey.GridHatBaseballcap] = "BEJSBOLÓWKA";
            t[(int)TextKey.GridHintCycleHat] = "Naciśnij {0}, by zmienić";
            t[(int)TextKey.GridAcceptUnavailable] = "NIEDOSTĘPNY";
            t[(int)TextKey.GridAcceptEdit] = "ZMIEŃ";
            t[(int)TextKey.GridAcceptReady] = "GOTOWY";
            t[(int)TextKey.GridTeamReady] = "GOTOWI {0} / {1}";
            t[(int)TextKey.GridShareOn] = "UDOST.: WŁ.";
            t[(int)TextKey.GridShareOff] = "UDOST.: WYŁ.";
            t[(int)TextKey.GridChefPublic] = "WŁASNY · PUBLIC.";
            t[(int)TextKey.GridChefPrivate] = "WŁASNY · PRYW.";
            t[(int)TextKey.GridHintChefPublic] = "Publiczny: udostępniany w pokoju (kliknij, by ukryć)";
            t[(int)TextKey.GridHintChefPrivate] = "Prywatny: nigdy nie wysyłany (kliknij, by udostępnić)";
            t[(int)TextKey.GridHintHatPublic] = "Czapka publiczna: wysyłana (kliknij, by ukryć)";
            t[(int)TextKey.GridHintHatPrivate] = "Czapka prywatna: nie wysyłana (kliknij, by udostępnić)";
            t[(int)TextKey.GridHintShareGlobalOff] = "Udostępnianie wyłączone: pliki nie będą wysyłane";
            t[(int)TextKey.GridHintShareInfo] = "Zobacz zasady udostępniania i poradnik prywatności";
            t[(int)TextKey.GridRandomOff] = "LOSOWY: WYŁ.";
            t[(int)TextKey.GridRandomStartup] = "LOSOWY: START";
            t[(int)TextKey.GridRandomPerLevel] = "LOSOWY: POZIOM";
            t[(int)TextKey.GridHintRandomOff] = "Losowy szef wyłączony (kliknij, by zmienić tryb)";
            t[(int)TextKey.GridHintRandomStartup] = "Losowy szef przy każdym uruchomieniu gry (kliknij, by zmienić)";
            t[(int)TextKey.GridHintRandomPerLevel] = "Losowy szef na każdym nowym poziomie (kliknij, by zmienić)";
            t[(int)TextKey.GridHintRandomRoll] = "Wylosuj szefa teraz";

            t[(int)TextKey.LobbyChangeChef] = "ZMIEŃ SZEFA";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Wybór szefa";
            t[(int)TextKey.ConfigGroupNetwork] = "Sieć";
            t[(int)TextKey.ConfigGridEnabledName] = "Siatka szefów";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Wyświetla niezależne poziome panele graczy z przewijaną siatką szefów. Wyłącz, aby wrócić do oryginalnej karuzeli.";
            t[(int)TextKey.ConfigGridDensityName] = "Gęstość siatki (1 gracz)";
            t[(int)TextKey.ConfigGridDensityDesc] = "Dostosuj rozmiar portretów przy wyborze kucharza w grze solo. Im większe portrety, tym mniej kucharzy na stronie.";
            t[(int)TextKey.ConfigGridDensitySpacious] = "Przestronna (6×4)";
            t[(int)TextKey.ConfigGridDensityCozy] = "Wygodna (7×5)";
            t[(int)TextKey.ConfigGridDensityStandard] = "Standardowa (9×6)";
            t[(int)TextKey.ConfigRandomChefName] = "Losowy szef";
            t[(int)TextKey.ConfigRandomChefDesc] = "Automatycznie losuje dostępnego szefa (unika duplikatów lokalnie, zachowuje czapki): Wyłączony, przy starcie lub co poziom.";
            t[(int)TextKey.ConfigRandomChefOff] = "Wyłączony";
            t[(int)TextKey.ConfigRandomChefStartup] = "Przy uruchomieniu";
            t[(int)TextKey.ConfigRandomChefPerLevel] = "Co poziom";
            t[(int)TextKey.ConfigShareAppearancesName] = "Udostępniaj pakiety wyglądów";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Automatycznie wysyła publiczne własne szefy i czapki graczom w pokoju. Wyłącz, aby wstrzymać wysyłanie (pozycje PRIVATE nigdy nie są wysyłane).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Maks. prędkość wysyłania (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Łączny limit wysyłania udostępnianych wyglądów w KiB/s (32–8192). Zaczyna działać od kolejnej sesji pokoju.";
            t[(int)TextKey.ConsentTitle] = "Pokazywanie własnych szefów";
            t[(int)TextKey.ConsentTermsHeading] = "Czy znajomi zobaczą moich własnych szefów?";
            t[(int)TextKey.ConsentTermsBody] = "Gdy włączone, znajomi zobaczą Twoich własnych szefów i czapki nawet bez ich instalowania (tylko podgląd, nie trafią na ich listę).\nJeśli znajomy ma już ten sam dodatek, zobaczy go nawet po wyłączeniu. Prywatne elementy nigdy nie są wysyłane.";
            t[(int)TextKey.ConsentGuideHeading] = "Gdzie możesz to zmienić w każdej chwili";
            t[(int)TextKey.ConsentGuideBody] = "1. Główny przełącznik: kliknij Udost. u góry ekranu wyboru szefa.\n2. Ukryj szefa: wybierz własnego szefa i kliknij Własny · Public./Pryw.\n3. Ukryj czapkę: wybierz własną czapkę i kliknij kłódkę po prawej.";
            t[(int)TextKey.ConsentToggleTitle] = "Pokazuj znajomym online moich własnych szefów i czapki";
            t[(int)TextKey.ConsentToggleDescOff] = "Wyłączone: gracze bez moda zobaczą zwykłego szefa (zmienisz u góry wyboru szefa)";
            t[(int)TextKey.ConsentToggleDescOn] = "Włączone: znajomi zobaczą publicznych szefów i czapki (zmienisz u góry wyboru szefa)";
            t[(int)TextKey.ConsentConfirmOff] = "Potwierdź (zostaw wył.)";
            t[(int)TextKey.ConsentConfirmOn] = "Potwierdź i włącz";
            return t;
        }

        private static string[] BuildBrazilian()
        {
            string[] t = NewTable();
            t[(int)TextKey.DialogDefaultInvalid] = "Chef padrão inválido";
            t[(int)TextKey.DialogMissingInfo] = "Arquivo INFO ausente: {0}";
            t[(int)TextKey.DialogMissingTexture] = "Textura principal ausente: {0}";
            t[(int)TextKey.DialogNameConflict] = "Conflito de nomes: {0}, {1}";
            t[(int)TextKey.DialogHatInvalid] = "Chapéu inválido: {0}";
            t[(int)TextKey.ShareDecodedLimit] = "Não é possível compartilhar {0}. Os modelos e texturas excedem {1} MiB.";
            t[(int)TextKey.ShareTransferLimit] = "Não é possível compartilhar {0}. O pacote excede {1} MiB.";
            t[(int)TextKey.ShareProtocolV1Limit] = "{0} excede o limite das versões antigas. Os colegas podem atualizar o mod ou instalar a aparência localmente.";
            t[(int)TextKey.MigrationTitle] = "Migrar chefs";
            t[(int)TextKey.MigrationPrompt] = "{0}   {1}\nMigrar chefs, chapéus e preferências desta pasta? Os arquivos originais serão movidos para BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationAccept] = "Migrar";
            t[(int)TextKey.MigrationNext] = "Próxima";
            t[(int)TextKey.MigrationLater] = "Mais tarde";
            t[(int)TextKey.MigrationProgress] = "Migrando chefs e chapéus. Não feche o jogo.";
            t[(int)TextKey.MigrationDone] = "Migração concluída. Os arquivos originais estão em BepInEx/plugin-backups.";
            t[(int)TextKey.MigrationFailed] = "Não foi possível concluir a migração. Confira a lista atual de chefs e as permissões dos arquivos antes de reiniciar o jogo.";

            t[(int)TextKey.GridTitle] = "CHEFS · {0}";
            t[(int)TextKey.GridBack] = "VOLTAR P1";
            t[(int)TextKey.EditList] = "Editar";
            t[(int)TextKey.EditActive] = "Ativos";
            t[(int)TextKey.EditInactive] = "Inativos";
            t[(int)TextKey.EditFirst] = "Primeiro";
            t[(int)TextKey.EditLobby] = "Troca no lobby";
            t[(int)TextKey.EditReload] = "Recarregar";
            t[(int)TextKey.EditError] = "Erro ao salvar";
            t[(int)TextKey.EditChanged] = "Arquivo alterado";
            t[(int)TextKey.EditSaved] = "Salvo";
            t[(int)TextKey.EditKeep] = "Mantenha um chef oficial desbloqueado";
            t[(int)TextKey.EditPreview] = "Prévia do chef";
            t[(int)TextKey.EditHover] = "Clique no retrato para escolher";
            t[(int)TextKey.EditDrag] = "Arraste para reordenar";
            t[(int)TextKey.EditDefault] = "Padrão";
            t[(int)TextKey.EditEnable] = "Ativar chef";
            t[(int)TextKey.EditDisable] = "Desativar chef";
            t[(int)TextKey.EditEarlier] = "Adiantar";
            t[(int)TextKey.EditLater] = "Adiar";
            t[(int)TextKey.EditInactiveHint] = "Ative o chef para mudar a ordem e o chapéu";
            t[(int)TextKey.EditReadError] = "Erro de leitura";
            t[(int)TextKey.EditApplyError] = "Salvo, erro ao atualizar";
            t[(int)TextKey.GridPlayerReady] = "P{0} PRONTO";
            t[(int)TextKey.GridPlayerSelecting] = "P{0} ESCOLHENDO";
            t[(int)TextKey.GridLocked] = "BLOQUEADO";
            t[(int)TextKey.GridNoAvailableChefs] = "NENHUM CHEF DISPONÍVEL";
            t[(int)TextKey.GridPreviewFailed] = "FALHA";
            t[(int)TextKey.GridPreviewLoading] = "CARREGANDO…";
            t[(int)TextKey.GridKindOriginal] = "ORIGINAL";
            t[(int)TextKey.GridKindCustom] = "PERSONALIZADO";
            t[(int)TextKey.GridHatDefault] = "CHAPÉU PADRÃO";
            t[(int)TextKey.GridHatNone] = "SEM CHAPÉU";
            t[(int)TextKey.GridHatFancy] = "CHAPÉU CHEF";
            t[(int)TextKey.GridHatSanta] = "PAPAI NOEL";
            t[(int)TextKey.GridHatBaseballcap] = "BONÉ";
            t[(int)TextKey.GridHintCycleHat] = "Pressione {0} para trocar";
            t[(int)TextKey.GridAcceptUnavailable] = "INDISPONÍVEL";
            t[(int)TextKey.GridAcceptEdit] = "EDITAR";
            t[(int)TextKey.GridAcceptReady] = "PRONTO";
            t[(int)TextKey.GridTeamReady] = "{0} / {1} PRONTOS";
            t[(int)TextKey.GridShareOn] = "COMPART.: SIM";
            t[(int)TextKey.GridShareOff] = "COMPART.: NÃO";
            t[(int)TextKey.GridChefPublic] = "PERS. · PÚBLICO";
            t[(int)TextKey.GridChefPrivate] = "PERS. · PRIVADO";
            t[(int)TextKey.GridHintChefPublic] = "Público: compartilhado na sala (clique p/ privado)";
            t[(int)TextKey.GridHintChefPrivate] = "Privado: nunca enviado (clique p/ compartilhar)";
            t[(int)TextKey.GridHintHatPublic] = "Chapéu público: compartilhado (clique p/ privado)";
            t[(int)TextKey.GridHintHatPrivate] = "Chapéu privado: nunca enviado (clique p/ compartilhar)";
            t[(int)TextKey.GridHintShareGlobalOff] = "Compartilhamento global desativado: sem envios";
            t[(int)TextKey.GridHintShareInfo] = "Ver acordo de compartilhamento e guia de privacidade";
            t[(int)TextKey.GridRandomOff] = "ALEAT.: NÃO";
            t[(int)TextKey.GridRandomStartup] = "ALEAT.: INÍCIO";
            t[(int)TextKey.GridRandomPerLevel] = "ALEAT.: FASE";
            t[(int)TextKey.GridHintRandomOff] = "Chef aleatório desativado (clique para trocar o modo)";
            t[(int)TextKey.GridHintRandomStartup] = "Chef aleatório ao abrir o jogo (clique para trocar)";
            t[(int)TextKey.GridHintRandomPerLevel] = "Chef aleatório a cada nova fase (clique para trocar)";
            t[(int)TextKey.GridHintRandomRoll] = "Sortear um chef agora";

            t[(int)TextKey.LobbyChangeChef] = "TROCAR CHEF";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Seleção de chef";
            t[(int)TextKey.ConfigGroupNetwork] = "Rede";
            t[(int)TextKey.ConfigGridEnabledName] = "Grade de chefs";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Exibe painéis horizontais independentes com grade rolável de chefs. Desative para usar o carrossel original.";
            t[(int)TextKey.ConfigGridDensityName] = "Densidade da grade (1 jogador)";
            t[(int)TextKey.ConfigGridDensityDesc] = "Ajuste o tamanho dos retratos ao escolher o chef no modo solo. Quanto maiores os retratos, menos chefs por página.";
            t[(int)TextKey.ConfigGridDensitySpacious] = "Ampla (6×4)";
            t[(int)TextKey.ConfigGridDensityCozy] = "Confortável (7×5)";
            t[(int)TextKey.ConfigGridDensityStandard] = "Padrão (9×6)";
            t[(int)TextKey.ConfigRandomChefName] = "Chef aleatório";
            t[(int)TextKey.ConfigRandomChefDesc] = "Sorteia automaticamente um chef disponível (evita repetidos no local e mantém chapéus): Desativado, ao iniciar ou a cada fase.";
            t[(int)TextKey.ConfigRandomChefOff] = "Desativado";
            t[(int)TextKey.ConfigRandomChefStartup] = "Ao iniciar";
            t[(int)TextKey.ConfigRandomChefPerLevel] = "Cada fase";
            t[(int)TextKey.ConfigShareAppearancesName] = "Compartilhar pacotes de visual";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Envia automaticamente chefs e chapéus personalizados públicos na sala. Desative para bloquear envios (itens PRIVATE nunca são enviados).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Velocidade máx. de envio (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Limite compartilhado de envio de visuais em KiB/s (32–8192). Passa a valer na próxima sessão de sala.";
            t[(int)TextKey.ConsentTitle] = "Exibir chefs personalizados";
            t[(int)TextKey.ConsentTermsHeading] = "Meus amigos podem ver meus chefs personalizados?";
            t[(int)TextKey.ConsentTermsBody] = "Quando ligado, seus amigos veem seus chefs e chapéus personalizados mesmo sem instalá-los (apenas exibição, não entra na lista deles).\nSe já tiverem o mesmo instalado, verão mesmo desligado. Itens marcados como Privado nunca são compartilhados.";
            t[(int)TextKey.ConsentGuideHeading] = "Onde mudar ou ocultar quando quiser";
            t[(int)TextKey.ConsentGuideBody] = "1. Botão geral: clique em Compart. no topo da tela Seleção de chef.\n2. Ocultar um chef: escolha um chef personalizado e clique em Pers. · Público/Privado.\n3. Ocultar um chapéu: escolha um chapéu personalizado e clique no cadeado à direita.";
            t[(int)TextKey.ConsentToggleTitle] = "Mostrar meus chefs e chapéus personalizados aos amigos";
            t[(int)TextKey.ConsentToggleDescOff] = "Desligado: quem não tem verá um chef oficial (mude no topo da Seleção de chef)";
            t[(int)TextKey.ConsentToggleDescOn] = "Ligado: seus amigos veem seus chefs e chapéus públicos (mude no topo da Seleção de chef)";
            t[(int)TextKey.ConsentConfirmOff] = "Confirmar (manter desligado)";
            t[(int)TextKey.ConsentConfirmOn] = "Confirmar e ligar";
            return t;
        }
    }
}
