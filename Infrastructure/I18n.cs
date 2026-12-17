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

        // Chef grid overlay
        GridTitle,
        GridBack,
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
        ConfigGridDensityComfortable,
        ConfigGridDensityCompact,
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

            t[(int)TextKey.GridTitle] = "CHEFS · {0}";
            t[(int)TextKey.GridBack] = "BACK P1";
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
            t[(int)TextKey.GridHintChefPublic] = "Public: uploads to lobby (click to make private)";
            t[(int)TextKey.GridHintChefPrivate] = "Private: never uploaded (click to share)";
            t[(int)TextKey.GridHintHatPublic] = "Hat public: uploads to lobby (click to make private)";
            t[(int)TextKey.GridHintHatPrivate] = "Hat private: never uploaded (click to share)";
            t[(int)TextKey.GridHintShareGlobalOff] = "Global sharing is off: no packages will be uploaded";

            t[(int)TextKey.LobbyChangeChef] = "CHANGE CHEF";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Chef Selection";
            t[(int)TextKey.ConfigGroupNetwork] = "Network";
            t[(int)TextKey.ConfigGridEnabledName] = "Chef Grid";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Show independent horizontal player panels with scrolling chef grids. Disable to use the original carousel.";
            t[(int)TextKey.ConfigGridDensityName] = "Single-Player Grid Density";
            t[(int)TextKey.ConfigGridDensityDesc] = "Grid density for single-player chef selection: Comfortable (9x6, larger portraits) or Compact (10x7, more chefs per page).";
            t[(int)TextKey.ConfigGridDensityComfortable] = "Comfortable (9x6)";
            t[(int)TextKey.ConfigGridDensityCompact] = "Compact (10x7)";
            t[(int)TextKey.ConfigShareAppearancesName] = "Share Appearance Packages";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Automatically upload public DIY chef and hat packages to lobby members. Disable to stop uploading (PRIVATE items are never uploaded; peers with the same local files still see them).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Max Upload Speed (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Shared appearance upload limit in KiB/s (32-8192). Takes effect on the next room session.";
            t[(int)TextKey.ConsentTitle] = "Appearance Sharing Guide";
            t[(int)TextKey.ConsentTermsHeading] = "Sharing Agreement & Privacy";
            t[(int)TextKey.ConsentTermsBody] = "When enabled, public DIY chefs and hats (not marked PRIVATE) are automatically packaged and sent to lobby members for display.\nDo not carry private or unauthorized creations while sharing is on. Peers who already have the exact same local files can still see them even with sharing off.";
            t[(int)TextKey.ConsentGuideHeading] = "How to Control Privacy Anytime";
            t[(int)TextKey.ConsentGuideBody] = "1. Global toggle: Use the top-right Share button in the chef grid or [Network] ShareAppearances in settings.\n2. Per-item privacy: Click the Custom badge on any DIY chef or the lock button beside a DIY hat in the chef grid.\n3. prefer.txt sync: Toggles write trailing PRIVATE on chef lines and PRIVATE_HAT=<hat> directives (also editable by hand).";
            t[(int)TextKey.ConsentToggleTitle] = "Share public DIY appearances in lobbies by default";
            t[(int)TextKey.ConsentToggleDescOff] = "Currently OFF: never upload packages (local matches still display)";
            t[(int)TextKey.ConsentToggleDescOn] = "Currently ON: share public DIY chefs & hats not marked PRIVATE";
            t[(int)TextKey.ConsentConfirmOff] = "Confirm (Do Not Upload)";
            t[(int)TextKey.ConsentConfirmOn] = "Agree & Enable Sharing";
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

            t[(int)TextKey.GridTitle] = "选择厨师 · {0} 位厨师";
            t[(int)TextKey.GridBack] = "返回 P1";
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
            t[(int)TextKey.GridHintChefPublic] = "公开：自动分享文件包（点击设为私有）";
            t[(int)TextKey.GridHintChefPrivate] = "私有：不向他人上传文件包（点击恢复公开）";
            t[(int)TextKey.GridHintHatPublic] = "帽子公开：自动分享文件包（点击设为私有）";
            t[(int)TextKey.GridHintHatPrivate] = "帽子私有：不向他人上传文件包（点击恢复公开）";
            t[(int)TextKey.GridHintShareGlobalOff] = "全局分享已关闭：所有外观均不向他人上传";

            t[(int)TextKey.LobbyChangeChef] = "切换厨师";

            t[(int)TextKey.ConfigModName] = "厨房暖暖 快速载入";
            t[(int)TextKey.ConfigGroupChefSelection] = "选择厨师";
            t[(int)TextKey.ConfigGroupNetwork] = "联机网络";
            t[(int)TextKey.ConfigGridEnabledName] = "厨师网格选人";
            t[(int)TextKey.ConfigGridEnabledDesc] = "启用多人横排独立滚动厨师网格（含街机大厅与世界地图入口）。关闭后恢复原版轮播选择。";
            t[(int)TextKey.ConfigGridDensityName] = "单人网格密度";
            t[(int)TextKey.ConfigGridDensityDesc] = "调整单人选厨师时的网格密度：宽松（9×6，头像更大）或紧凑（10×7，同屏显示更多厨师）。";
            t[(int)TextKey.ConfigGridDensityComfortable] = "宽松 (9×6)";
            t[(int)TextKey.ConfigGridDensityCompact] = "紧凑 (10×7)";
            t[(int)TextKey.ConfigShareAppearancesName] = "联机共享外观包";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "开启后自动向同房间玩家共享公开的额外厨师与帽子文件包；关闭后不向他人上传（标记 PRIVATE 的项始终不上传；对方本地已安装同款时仍可匹配显示）。";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "最大上传速度（KiB/s）";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "联机共享自定义外观时的总上传限速（32–8192 KiB/s），所有上传共用此上限。下次进入房间时生效。";
            t[(int)TextKey.ConsentTitle] = "联机外观共享协议与指引";
            t[(int)TextKey.ConsentTermsHeading] = "共享说明与隐私约定";
            t[(int)TextKey.ConsentTermsBody] = "开启共享后，联机时会自动将你未标记为私有的 DIY 厨师与帽子打包发送给同房间玩家显示。\n请勿在开启共享时携带未获授权或需保密的私人作品联机；若对方本地原本就安装了同款文件，即使关闭共享也仍可匹配显示。";
            t[(int)TextKey.ConsentGuideHeading] = "如何随时开关或设为私有";
            t[(int)TextKey.ConsentGuideBody] = "1. 全局开关：在「选择厨师」界面顶部点击「联机分享」，或在设置面板修改 [Network] ShareAppearances。\n2. 单项私有：选中任意 DIY 厨师点击「额外厨师 · 公开/私有」，或点击 DIY 帽子栏右侧的锁图标一键切换。\n3. 文件标记：切换会自动写入 prefer.txt（厨师行尾加 PRIVATE，帽子写 PRIVATE_HAT=<帽子名>），也支持手改热刷新。";
            t[(int)TextKey.ConsentToggleTitle] = "我已知晓以上说明，默认向同房间玩家共享公开的 DIY 外观";
            t[(int)TextKey.ConsentToggleDescOff] = "当前关闭：默认不向他人上传任何外观包（仅对方本地有同款时匹配显示）";
            t[(int)TextKey.ConsentToggleDescOn] = "当前开启：自动共享未标记 PRIVATE 的公开 DIY 厨师与帽子";
            t[(int)TextKey.ConsentConfirmOff] = "确认（暂不默认上传）";
            t[(int)TextKey.ConsentConfirmOn] = "同意并开启默认共享";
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

            t[(int)TextKey.GridTitle] = "選擇廚師 · {0} 位廚師";
            t[(int)TextKey.GridBack] = "返回 P1";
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
            t[(int)TextKey.GridHintChefPublic] = "公開：自動分享檔案包（點擊設為私有）";
            t[(int)TextKey.GridHintChefPrivate] = "私有：不向他人上傳檔案包（點擊恢復公開）";
            t[(int)TextKey.GridHintHatPublic] = "帽子公開：自動分享檔案包（點擊設為私有）";
            t[(int)TextKey.GridHintHatPrivate] = "帽子私有：不向他人上傳檔案包（點擊恢復公開）";
            t[(int)TextKey.GridHintShareGlobalOff] = "全域分享已關閉：所有外觀皆不向他人上傳";

            t[(int)TextKey.LobbyChangeChef] = "切換廚師";

            t[(int)TextKey.ConfigModName] = "廚房暖暖 快速載入";
            t[(int)TextKey.ConfigGroupChefSelection] = "選擇廚師";
            t[(int)TextKey.ConfigGroupNetwork] = "連線網路";
            t[(int)TextKey.ConfigGridEnabledName] = "廚師網格選角";
            t[(int)TextKey.ConfigGridEnabledDesc] = "啟用多人橫排獨立捲動廚師網格（含街機大廳與世界地圖入口）。關閉後恢復原版輪播選擇。";
            t[(int)TextKey.ConfigGridDensityName] = "單人網格密度";
            t[(int)TextKey.ConfigGridDensityDesc] = "調整單人選角時的網格密度：寬鬆（9×6，頭像更大）或緊湊（10×7，同屏顯示更多廚師）。";
            t[(int)TextKey.ConfigGridDensityComfortable] = "寬鬆 (9×6)";
            t[(int)TextKey.ConfigGridDensityCompact] = "緊湊 (10×7)";
            t[(int)TextKey.ConfigShareAppearancesName] = "連線分享外觀包";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "開啟後自動向同房間玩家分享公開的自訂廚師與帽子檔案包；關閉後不向他人上傳（標記 PRIVATE 的項目一律不上傳；對方本機已安裝同款時仍可配對顯示）。";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "最大上傳速度（KiB/s）";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "連線分享自訂外觀時的總上傳限速（32–8192 KiB/s），所有上傳共用此上限。下次進入房間時生效。";
            t[(int)TextKey.ConsentTitle] = "連線外觀分享協議與指引";
            t[(int)TextKey.ConsentTermsHeading] = "分享說明與隱私約定";
            t[(int)TextKey.ConsentTermsBody] = "開啟分享後，連線時會自動將你未標記為私有的自訂廚師與帽子打包傳送給同房間玩家顯示。\n請勿在開啟分享時攜帶未獲授權或需保密的私人作品連線；若對方本機原本就安裝了同款檔案，即使關閉分享也仍可配對顯示。";
            t[(int)TextKey.ConsentGuideHeading] = "如何隨時開關或設為私有";
            t[(int)TextKey.ConsentGuideBody] = "1. 全域開關：在「選擇廚師」介面頂部點擊「連線分享」，或在設定面板修改 [Network] ShareAppearances。\n2. 單項私有：選中任意自訂廚師點擊「自訂廚師 · 公開/私有」，或點擊自訂帽子欄右側鎖圖示一鍵切換。\n3. 檔案標記：切換會自動寫入 prefer.txt（廚師行尾加 PRIVATE，帽子寫 PRIVATE_HAT=<帽子名>），亦支援手改熱刷新。";
            t[(int)TextKey.ConsentToggleTitle] = "我已知悉以上說明，預設向同房間玩家分享公開的自訂外觀";
            t[(int)TextKey.ConsentToggleDescOff] = "目前關閉：預設不向他人上傳任何外觀包（僅對方本機有同款時配對顯示）";
            t[(int)TextKey.ConsentToggleDescOn] = "目前開啟：自動分享未標記 PRIVATE 的公開自訂廚師與帽子";
            t[(int)TextKey.ConsentConfirmOff] = "確認（暫不預設上傳）";
            t[(int)TextKey.ConsentConfirmOn] = "同意並開啟預設分享";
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

            t[(int)TextKey.GridTitle] = "シェフ選択 · {0} 人";
            t[(int)TextKey.GridBack] = "戻る P1";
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

            t[(int)TextKey.LobbyChangeChef] = "シェフ変更";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "シェフ選択";
            t[(int)TextKey.ConfigGroupNetwork] = "ネットワーク";
            t[(int)TextKey.ConfigGridEnabledName] = "シェフグリッド";
            t[(int)TextKey.ConfigGridEnabledDesc] = "プレイヤーごとの横並びグリッド選択画面を表示します。オフにすると元のカルーセル選択に戻ります。";
            t[(int)TextKey.ConfigGridDensityName] = "1人用グリッド密度";
            t[(int)TextKey.ConfigGridDensityDesc] = "1人プレイ時のグリッド表示密度：ゆったり（9×6・アイコン大きめ）またはコンパクト（10×7・一覧性重視）。";
            t[(int)TextKey.ConfigGridDensityComfortable] = "ゆったり (9×6)";
            t[(int)TextKey.ConfigGridDensityCompact] = "コンパクト (10×7)";
            t[(int)TextKey.ConfigShareAppearancesName] = "外見パックを共有";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "公開設定のカスタムシェフ・帽子パックを同室プレイヤーへ自動共有します。オフにすると送信しません（PRIVATE 指定は常に未送信。相手が同一ファイルを所持していれば表示されます）。";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "最大アップロード速度 (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "マルチプレイで外見を共有する際の合計アップロード上限（32～8192 KiB/s）。次回の部屋参加時から反映されます。";
            t[(int)TextKey.ConsentTitle] = "外見共有の規約とガイド";
            t[(int)TextKey.ConsentTermsHeading] = "共有の仕組みとプライバシー";
            t[(int)TextKey.ConsentTermsBody] = "共有をオンにすると、PRIVATE 指定のないカスタムシェフ・帽子パックが同室プレイヤーへ自動送信されます。\n未許可または非公開にしたい作品は共有オンのまま持ち込まないでください。相手が同じローカルファイルを所持している場合はオフでも表示されます。";
            t[(int)TextKey.ConsentGuideHeading] = "いつでも設定・非公開化する方法";
            t[(int)TextKey.ConsentGuideBody] = "1. 全体切替：シェフ選択画面の上部「共有」ボタン、または設定の [Network] ShareAppearances で切替できます。\n2. 個別非公開：カスタムシェフの「カスタム · 公開/非公開」や、カスタム帽子欄右端の鍵アイコンをクリック。\n3. prefer.txt 連携：行末の PRIVATE や PRIVATE_HAT=<帽子名> として自動保存され、手動編集にも対応します。";
            t[(int)TextKey.ConsentToggleTitle] = "上記を理解し、公開カスタム外見の既定共有を有効にする";
            t[(int)TextKey.ConsentToggleDescOff] = "現在オフ：外見パックは送信されません（相手が同一ファイル所持時は表示）";
            t[(int)TextKey.ConsentToggleDescOn] = "現在オン：PRIVATE 指定のないカスタムシェフ・帽子を自動共有します";
            t[(int)TextKey.ConsentConfirmOff] = "確認（共有オフで続ける）";
            t[(int)TextKey.ConsentConfirmOn] = "同意して共有をオンにする";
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

            t[(int)TextKey.GridTitle] = "셰프 선택 · {0}명";
            t[(int)TextKey.GridBack] = "뒤로 P1";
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

            t[(int)TextKey.LobbyChangeChef] = "셰프 변경";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "셰프 선택";
            t[(int)TextKey.ConfigGroupNetwork] = "네트워크";
            t[(int)TextKey.ConfigGridEnabledName] = "셰프 그리드";
            t[(int)TextKey.ConfigGridEnabledDesc] = "플레이어별 가로 스크롤 셰프 그리드 패널을 표시합니다. 끄면 기본 회전식 선택 화면으로 돌아갑니다.";
            t[(int)TextKey.ConfigGridDensityName] = "1인 그리드 밀도";
            t[(int)TextKey.ConfigGridDensityDesc] = "1인 셰프 선택 화면의 그리드 밀도입니다. 여유롭게(9×6, 큰 초상화) 또는 조밀하게(10×7, 한 화면에 더 많이) 중 선택하세요.";
            t[(int)TextKey.ConfigGridDensityComfortable] = "여유롭게 (9×6)";
            t[(int)TextKey.ConfigGridDensityCompact] = "조밀하게 (10×7)";
            t[(int)TextKey.ConfigShareAppearancesName] = "외모 패키지 공유";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "공개 커스텀 셰프 및 모자 패키지를 로비 플레이어에게 자동 업로드합니다. 끄면 업로드하지 않습니다(PRIVATE 항목은 항상 업로드 제외, 동일한 로컬 파일이 있으면 표시됨).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "최대 업로드 속도 (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "멀티플레이 외모 공유 시 전체 업로드 속도 제한(32~8192 KiB/s)입니다. 다음 방 세션부터 적용됩니다.";
            t[(int)TextKey.ConsentTitle] = "외모 공유 약관 및 안내";
            t[(int)TextKey.ConsentTermsHeading] = "공유 방식 및 개인정보 보호";
            t[(int)TextKey.ConsentTermsBody] = "공유를 켜면 PRIVATE로 지정되지 않은 커스텀 셰프와 모자 패키지가 같은 방 플레이어에게 자동 전송됩니다.\n비공개 또는 미허가 작품은 공유를 켠 상태로 사용하지 마세요. 상대방 로컬에 동일한 파일이 있으면 공유를 꺼도 표시됩니다.";
            t[(int)TextKey.ConsentGuideHeading] = "언제든지 비공개 설정하는 방법";
            t[(int)TextKey.ConsentGuideBody] = "1. 전체 토글: 셰프 선택 화면 상단의 「공유」 버튼 또는 설정의 [Network] ShareAppearances에서 변경할 수 있습니다.\n2. 개별 비공개: 커스텀 셰프의 「커스텀 · 공개/비공개」 버튼이나 커스텀 모자 오른쪽 자물쇠 아이콘을 클릭하세요.\n3. prefer.txt 연동: 셰프 줄 끝의 PRIVATE 및 PRIVATE_HAT=<모자명>으로 자동 저장되며 수동 편집도 지원합니다.";
            t[(int)TextKey.ConsentToggleTitle] = "위 안내를 확인했으며 공개 커스텀 외모를 기본 공유합니다";
            t[(int)TextKey.ConsentToggleDescOff] = "현재 꺼짐: 패키지를 업로드하지 않음 (동일 로컬 파일만 일치 표시)";
            t[(int)TextKey.ConsentToggleDescOn] = "현재 켜짐: PRIVATE가 아닌 커스텀 셰프와 모자를 자동 공유";
            t[(int)TextKey.ConsentConfirmOff] = "확인 (업로드 안 함)";
            t[(int)TextKey.ConsentConfirmOn] = "동의 및 기본 공유 켜기";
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

            t[(int)TextKey.GridTitle] = "CHEFS · {0}";
            t[(int)TextKey.GridBack] = "RETOUR P1";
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

            t[(int)TextKey.LobbyChangeChef] = "CHANGER CHEF";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Sélection du chef";
            t[(int)TextKey.ConfigGroupNetwork] = "Réseau";
            t[(int)TextKey.ConfigGridEnabledName] = "Grille des chefs";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Affiche des panneaux horizontaux indépendants avec grille déroulante des chefs. Désactivez pour utiliser le carrousel d'origine.";
            t[(int)TextKey.ConfigGridDensityName] = "Densité de la grille solo";
            t[(int)TextKey.ConfigGridDensityDesc] = "Densité de la grille en solo : Confort (9×6, portraits plus grands) ou Compact (10×7, plus de chefs affichés).";
            t[(int)TextKey.ConfigGridDensityComfortable] = "Confort (9×6)";
            t[(int)TextKey.ConfigGridDensityCompact] = "Compact (10×7)";
            t[(int)TextKey.ConfigShareAppearancesName] = "Partager les packs d'apparence";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Envoie automatiquement les chefs et chapeaux personnalisés publics aux joueurs du salon. Désactivez pour bloquer l'envoi (les éléments PRIVATE ne sont jamais envoyés).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Vitesse d'envoi max. (Kio/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Limite globale d'envoi pour le partage d'apparences en Kio/s (32–8192). Prend effet à la prochaine session de salon.";
            t[(int)TextKey.ConsentTitle] = "Accord de partage d'apparences";
            t[(int)TextKey.ConsentTermsHeading] = "Conditions de partage et confidentialité";
            t[(int)TextKey.ConsentTermsBody] = "Lorsque le partage est activé, vos chefs et chapeaux personnalisés publics (sans PRIVATE) sont envoyés automatiquement aux joueurs du salon.\nN'utilisez pas de créations privées ou non autorisées avec le partage actif. Les joueurs possédant déjà les mêmes fichiers locaux continueront de les voir même si le partage est désactivé.";
            t[(int)TextKey.ConsentGuideHeading] = "Gérer la confidentialité à tout moment";
            t[(int)TextKey.ConsentGuideBody] = "1. Bouton global : cliquez sur Partage en haut de la grille des chefs ou modifiez [Network] ShareAppearances.\n2. Par élément : cliquez sur le badge Perso d'un chef ou le cadenas à droite d'un chapeau personnalisé.\n3. Synchronisation prefer.txt : ajoute PRIVATE en fin de ligne de chef ou PRIVATE_HAT=<nom> (modifiable à la main).";
            t[(int)TextKey.ConsentToggleTitle] = "Partager mes apparences publiques par défaut en salon";
            t[(int)TextKey.ConsentToggleDescOff] = "Désactivé : aucun paquet envoyé (correspondance locale uniquement)";
            t[(int)TextKey.ConsentToggleDescOn] = "Activé : partage les chefs et chapeaux personnalisés sans PRIVATE";
            t[(int)TextKey.ConsentConfirmOff] = "Confirmer (ne pas envoyer)";
            t[(int)TextKey.ConsentConfirmOn] = "Accepter et activer le partage";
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

            t[(int)TextKey.GridTitle] = "CHEF · {0}";
            t[(int)TextKey.GridBack] = "INDIETRO P1";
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

            t[(int)TextKey.LobbyChangeChef] = "CAMBIA CHEF";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Selezione chef";
            t[(int)TextKey.ConfigGroupNetwork] = "Rete";
            t[(int)TextKey.ConfigGridEnabledName] = "Griglia chef";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Mostra pannelli orizzontali indipendenti con griglia scorrevole degli chef. Disattiva per usare il carosello originale.";
            t[(int)TextKey.ConfigGridDensityName] = "Densità griglia giocatore singolo";
            t[(int)TextKey.ConfigGridDensityDesc] = "Densità della griglia in singolo: Ampia (9×6, ritratti più grandi) o Compatta (10×7, più chef visibili).";
            t[(int)TextKey.ConfigGridDensityComfortable] = "Ampia (9×6)";
            t[(int)TextKey.ConfigGridDensityCompact] = "Compatta (10×7)";
            t[(int)TextKey.ConfigShareAppearancesName] = "Condividi pacchetti aspetto";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Invia automaticamente chef e cappelli personalizzati pubblici agli altri giocatori nella stanza. Disattiva per bloccare l'invio (gli elementi PRIVATE non vengono mai inviati).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Velocità massima invio (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Limite complessivo di invio per la condivisione degli aspetti in KiB/s (32–8192). Ha effetto dalla prossima stanza.";
            t[(int)TextKey.ConsentTitle] = "Guida condivisione aspetti";
            t[(int)TextKey.ConsentTermsHeading] = "Accordo di condivisione e privacy";
            t[(int)TextKey.ConsentTermsBody] = "Quando attiva, chef e cappelli personalizzati pubblici (senza PRIVATE) vengono inviati automaticamente agli altri giocatori nella stanza.\nNon usare creazioni private o non autorizzate con la condivisione attiva. Chi possiede già gli stessi file locali li vedrà comunque anche a condivisione spenta.";
            t[(int)TextKey.ConsentGuideHeading] = "Come gestire la privacy in ogni momento";
            t[(int)TextKey.ConsentGuideBody] = "1. Interruttore globale: usa il pulsante Condiv. in alto nella griglia chef o [Network] ShareAppearances nelle impostazioni.\n2. Singoli elementi: clicca sul badge Pers. di uno chef o sul lucchetto accanto a un cappello personalizzato.\n3. prefer.txt: salva automaticamente PRIVATE sulla riga dello chef e PRIVATE_HAT=<nome> (modificabile anche a mano).";
            t[(int)TextKey.ConsentToggleTitle] = "Condividi per impostazione predefinita gli aspetti pubblici";
            t[(int)TextKey.ConsentToggleDescOff] = "Disattivata: nessun invio di pacchetti (solo corrispondenza locale)";
            t[(int)TextKey.ConsentToggleDescOn] = "Attiva: condivide chef e cappelli personalizzati non PRIVATE";
            t[(int)TextKey.ConsentConfirmOff] = "Conferma (non inviare)";
            t[(int)TextKey.ConsentConfirmOn] = "Accetta e attiva condivisione";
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

            t[(int)TextKey.GridTitle] = "KÖCHE · {0}";
            t[(int)TextKey.GridBack] = "ZURÜCK P1";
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

            t[(int)TextKey.LobbyChangeChef] = "KOCH WECHSELN";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Kochauswahl";
            t[(int)TextKey.ConfigGroupNetwork] = "Netzwerk";
            t[(int)TextKey.ConfigGridEnabledName] = "Koch-Raster";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Zeigt unabhängige horizontale Spielerfelder mit scrollbarem Koch-Raster. Deaktivieren für das ursprüngliche Karussell.";
            t[(int)TextKey.ConfigGridDensityName] = "Einzelspieler-Rasterdichte";
            t[(int)TextKey.ConfigGridDensityDesc] = "Rasterdichte im Einzelspieler-Modus: Komfort (9×6, größere Porträts) oder Kompakt (10×7, mehr Köche pro Seite).";
            t[(int)TextKey.ConfigGridDensityComfortable] = "Komfort (9×6)";
            t[(int)TextKey.ConfigGridDensityCompact] = "Kompakt (10×7)";
            t[(int)TextKey.ConfigShareAppearancesName] = "Look-Pakete teilen";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Lädt öffentliche benutzerdefinierte Köche und Hüte automatisch für Mitspieler hoch. Deaktivieren, um Uploads zu sperren (PRIVATE-Einträge werden nie hochgeladen).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Max. Upload-Rate (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Gemeinsames Upload-Limit für geteilte Looks in KiB/s (32–8192). Wird ab der nächsten Raum-Sitzung wirksam.";
            t[(int)TextKey.ConsentTitle] = "Hinweis zum Teilen von Looks";
            t[(int)TextKey.ConsentTermsHeading] = "Vereinbarung & Datenschutz";
            t[(int)TextKey.ConsentTermsBody] = "Bei aktiviertem Teilen werden öffentliche eigene Köche und Hüte (ohne PRIVATE) automatisch an Mitspieler in der Lobby gesendet.\nVerwende keine privaten oder nicht freigegebenen Werke bei aktivem Teilen. Mitspieler mit identischen lokalen Dateien sehen sie auch ohne Upload.";
            t[(int)TextKey.ConsentGuideHeading] = "Datenschutz jederzeit anpassen";
            t[(int)TextKey.ConsentGuideBody] = "1. Globaler Schalter: Oben im Koch-Raster auf „Teilen“ klicken oder [Network] ShareAppearances in den Einstellungen ändern.\n2. Einzeln privat setzen: Auf das Eigen-Abzeichen eines Kochs oder das Schloss-Symbol neben einem eigenen Hut klicken.\n3. prefer.txt: Schreibt automatisch PRIVATE ans Zeilenende bzw. PRIVATE_HAT=<Hut> (auch manuell bearbeitbar).";
            t[(int)TextKey.ConsentToggleTitle] = "Öffentliche eigene Looks standardmäßig in Lobbys teilen";
            t[(int)TextKey.ConsentToggleDescOff] = "Derzeit AUS: keine Pakete werden hochgeladen (nur lokaler Abgleich)";
            t[(int)TextKey.ConsentToggleDescOn] = "Derzeit AN: teilt eigene Köche & Hüte ohne PRIVATE-Markierung";
            t[(int)TextKey.ConsentConfirmOff] = "Bestätigen (nicht hochladen)";
            t[(int)TextKey.ConsentConfirmOn] = "Zustimmen & Teilen aktivieren";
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

            t[(int)TextKey.GridTitle] = "CHEFS · {0}";
            t[(int)TextKey.GridBack] = "ATRÁS P1";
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

            t[(int)TextKey.LobbyChangeChef] = "CAMBIAR CHEF";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Selección de chef";
            t[(int)TextKey.ConfigGroupNetwork] = "Red";
            t[(int)TextKey.ConfigGridEnabledName] = "Cuadrícula de chefs";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Muestra paneles horizontales independientes con cuadrícula desplazable de chefs. Desactívalo para usar el carrusel original.";
            t[(int)TextKey.ConfigGridDensityName] = "Densidad de cuadrícula (1 jugador)";
            t[(int)TextKey.ConfigGridDensityDesc] = "Densidad de la cuadrícula en modo individual: Cómoda (9×6, retratos más grandes) o Compacta (10×7, más chefs visibles).";
            t[(int)TextKey.ConfigGridDensityComfortable] = "Cómoda (9×6)";
            t[(int)TextKey.ConfigGridDensityCompact] = "Compacta (10×7)";
            t[(int)TextKey.ConfigShareAppearancesName] = "Compartir paquetes de aspecto";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Envía automáticamente chefs y sombreros personalizados públicos a la sala. Desactívalo para no subir archivos (los marcados como PRIVATE nunca se suben).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Velocidad máx. de subida (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Límite compartido de subida de aspectos en KiB/s (32–8192). Se aplica en la siguiente sesión de sala.";
            t[(int)TextKey.ConsentTitle] = "Acuerdo de envío de aspectos";
            t[(int)TextKey.ConsentTermsHeading] = "Condiciones de uso y privacidad";
            t[(int)TextKey.ConsentTermsBody] = "Al activar el envío, tus chefs y sombreros personalizados públicos (sin PRIVATE) se empaquetan y envían automáticamente a la sala.\nNo lleves creaciones privadas o sin permiso con el envío activo. Quienes ya tengan los mismos archivos locales podrán verlos incluso con el envío desactivado.";
            t[(int)TextKey.ConsentGuideHeading] = "Cómo gestionar la privacidad";
            t[(int)TextKey.ConsentGuideBody] = "1. Control global: usa el botón Compartir arriba en la cuadrícula de chefs o [Network] ShareAppearances en ajustes.\n2. Por elemento: pulsa la etiqueta Pers. de un chef o el candado junto a un sombrero personalizado.\n3. prefer.txt: escribe automáticamente PRIVATE al final de la línea del chef o PRIVATE_HAT=<nombre> (también editable a mano).";
            t[(int)TextKey.ConsentToggleTitle] = "Compartir aspectos personalizados públicos por defecto";
            t[(int)TextKey.ConsentToggleDescOff] = "Desactivado: no se sube ningún archivo (solo coincidencia local)";
            t[(int)TextKey.ConsentToggleDescOn] = "Activado: comparte chefs y sombreros públicos sin PRIVATE";
            t[(int)TextKey.ConsentConfirmOff] = "Confirmar (no subir)";
            t[(int)TextKey.ConsentConfirmOn] = "Aceptar y activar envío";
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

            t[(int)TextKey.GridTitle] = "ШЕФЫ · {0}";
            t[(int)TextKey.GridBack] = "НАЗАД P1";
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

            t[(int)TextKey.LobbyChangeChef] = "СМЕНИТЬ ШЕФА";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Выбор шефа";
            t[(int)TextKey.ConfigGroupNetwork] = "Сеть";
            t[(int)TextKey.ConfigGridEnabledName] = "Сетка шефов";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Показывает отдельные горизонтальные панели игроков с прокручиваемой сеткой шефов. Отключите, чтобы вернуть исходную карусель.";
            t[(int)TextKey.ConfigGridDensityName] = "Плотность сетки (1 игрок)";
            t[(int)TextKey.ConfigGridDensityDesc] = "Плотность сетки в одиночном режиме: просторная (9×6, крупные портреты) или компактная (10×7, больше шефов на экране).";
            t[(int)TextKey.ConfigGridDensityComfortable] = "Просторная (9×6)";
            t[(int)TextKey.ConfigGridDensityCompact] = "Компактная (10×7)";
            t[(int)TextKey.ConfigShareAppearancesName] = "Обмен пакетами обликов";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Автоматически отправляет общие пользовательские облики и шляпы участникам комнаты. Отключите, чтобы запретить отдачу (пункты PRIVATE никогда не отправляются).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Макс. скорость отдачи (КиБ/с)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Общий лимит отдачи при обмене обликами в КиБ/с (32–8192). Вступает в силу со следующей игровой комнаты.";
            t[(int)TextKey.ConsentTitle] = "Соглашение об обмене обликами";
            t[(int)TextKey.ConsentTermsHeading] = "Условия обмена и приватность";
            t[(int)TextKey.ConsentTermsBody] = "При включённом обмене ваши общие пользовательские шефы и шляпы (без метки PRIVATE) автоматически отправляются участникам комнаты.\nНе используйте личные или неразрешённые работы при включённом обмене. Игроки с такими же локальными файлами увидят их даже при выключенной отправке.";
            t[(int)TextKey.ConsentGuideHeading] = "Как управлять приватностью";
            t[(int)TextKey.ConsentGuideBody] = "1. Общий переключатель: кнопка «Обмен» сверху в сетке шефов или параметр [Network] ShareAppearances в настройках.\n2. Отдельные элементы: нажмите на метку своего шефа или на замок рядом со своей шляпой.\n3. prefer.txt: автоматически добавляет PRIVATE в конец строки шефа и строки PRIVATE_HAT=<шляпа> (можно править вручную).";
            t[(int)TextKey.ConsentToggleTitle] = "Разрешить отправку общих пользовательских обликов по умолчанию";
            t[(int)TextKey.ConsentToggleDescOff] = "Сейчас ВЫКЛ: файлы не отправляются (только локальное совпадение)";
            t[(int)TextKey.ConsentToggleDescOn] = "Сейчас ВКЛ: отправка шефов и шляп без метки PRIVATE";
            t[(int)TextKey.ConsentConfirmOff] = "Подтвердить (не отправлять)";
            t[(int)TextKey.ConsentConfirmOn] = "Согласиться и включить обмен";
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

            t[(int)TextKey.GridTitle] = "SZEFOWIE · {0}";
            t[(int)TextKey.GridBack] = "WRÓĆ P1";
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

            t[(int)TextKey.LobbyChangeChef] = "ZMIEŃ SZEFA";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Wybór szefa";
            t[(int)TextKey.ConfigGroupNetwork] = "Sieć";
            t[(int)TextKey.ConfigGridEnabledName] = "Siatka szefów";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Wyświetla niezależne poziome panele graczy z przewijaną siatką szefów. Wyłącz, aby wrócić do oryginalnej karuzeli.";
            t[(int)TextKey.ConfigGridDensityName] = "Gęstość siatki (1 gracz)";
            t[(int)TextKey.ConfigGridDensityDesc] = "Gęstość siatki dla jednego gracza: Wygodna (9×6, większe portrety) lub Zwarta (10×7, więcej szefów na ekranie).";
            t[(int)TextKey.ConfigGridDensityComfortable] = "Wygodna (9×6)";
            t[(int)TextKey.ConfigGridDensityCompact] = "Zwarta (10×7)";
            t[(int)TextKey.ConfigShareAppearancesName] = "Udostępniaj pakiety wyglądów";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Automatycznie wysyła publiczne własne szefy i czapki graczom w pokoju. Wyłącz, aby wstrzymać wysyłanie (pozycje PRIVATE nigdy nie są wysyłane).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Maks. prędkość wysyłania (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Łączny limit wysyłania udostępnianych wyglądów w KiB/s (32–8192). Zaczyna działać od kolejnej sesji pokoju.";
            t[(int)TextKey.ConsentTitle] = "Zasady udostępniania wyglądów";
            t[(int)TextKey.ConsentTermsHeading] = "Umowa i prywatność";
            t[(int)TextKey.ConsentTermsBody] = "Po włączeniu publiczne własne szefy i czapki (bez oznaczenia PRIVATE) są automatycznie wysyłane graczom w pokoju.\nNie używaj prywatnych lub nieautoryzowanych prac przy włączonym wysyłaniu. Gracze z identycznymi plikami lokalnymi i tak je zobaczą nawet po wyłączeniu.";
            t[(int)TextKey.ConsentGuideHeading] = "Jak zarządzać prywatnością";
            t[(int)TextKey.ConsentGuideBody] = "1. Przełącznik globalny: przycisk Udost. u góry siatki szefów lub [Network] ShareAppearances w ustawieniach.\n2. Pojedyncze elementy: kliknij etykietę Własny przy szefie lub kłódkę przy własnej czapce.\n3. prefer.txt: automatycznie zapisuje PRIVATE na końcu wiersza szefa oraz PRIVATE_HAT=<czapka> (można też edytować ręcznie).";
            t[(int)TextKey.ConsentToggleTitle] = "Domyślnie udostępniaj publiczne własne wyglądy w pokoju";
            t[(int)TextKey.ConsentToggleDescOff] = "Obecnie WYŁ.: żadne pakiety nie są wysyłane (tylko dopasowanie lokalne)";
            t[(int)TextKey.ConsentToggleDescOn] = "Obecnie WŁ.: udostępniane są elementy bez oznaczenia PRIVATE";
            t[(int)TextKey.ConsentConfirmOff] = "Potwierdź (nie wysyłaj)";
            t[(int)TextKey.ConsentConfirmOn] = "Akceptuj i włącz wysyłanie";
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

            t[(int)TextKey.GridTitle] = "CHEFS · {0}";
            t[(int)TextKey.GridBack] = "VOLTAR P1";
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

            t[(int)TextKey.LobbyChangeChef] = "TROCAR CHEF";

            t[(int)TextKey.ConfigModName] = "DIYChef FastInit";
            t[(int)TextKey.ConfigGroupChefSelection] = "Seleção de chef";
            t[(int)TextKey.ConfigGroupNetwork] = "Rede";
            t[(int)TextKey.ConfigGridEnabledName] = "Grade de chefs";
            t[(int)TextKey.ConfigGridEnabledDesc] = "Exibe painéis horizontais independentes com grade rolável de chefs. Desative para usar o carrossel original.";
            t[(int)TextKey.ConfigGridDensityName] = "Densidade da grade (1 jogador)";
            t[(int)TextKey.ConfigGridDensityDesc] = "Densidade da grade no modo solo: Confortável (9×6, retratos maiores) ou Compacta (10×7, mais chefs por tela).";
            t[(int)TextKey.ConfigGridDensityComfortable] = "Confortável (9×6)";
            t[(int)TextKey.ConfigGridDensityCompact] = "Compacta (10×7)";
            t[(int)TextKey.ConfigShareAppearancesName] = "Compartilhar pacotes de visual";
            t[(int)TextKey.ConfigShareAppearancesDesc] = "Envia automaticamente chefs e chapéus personalizados públicos na sala. Desative para bloquear envios (itens PRIVATE nunca são enviados).";
            t[(int)TextKey.ConfigMaxUploadKiBpsName] = "Velocidade máx. de envio (KiB/s)";
            t[(int)TextKey.ConfigMaxUploadKiBpsDesc] = "Limite compartilhado de envio de visuais em KiB/s (32–8192). Passa a valer na próxima sessão de sala.";
            t[(int)TextKey.ConsentTitle] = "Acordo de compartilhamento";
            t[(int)TextKey.ConsentTermsHeading] = "Termos de envio e privacidade";
            t[(int)TextKey.ConsentTermsBody] = "Com o compartilhamento ativado, chefs e chapéus personalizados públicos (sem PRIVATE) são enviados automaticamente aos jogadores da sala.\nNão use criações privadas ou sem permissão com o envio ligado. Quem já possui os mesmos arquivos locais continuará vendo mesmo com o envio desligado.";
            t[(int)TextKey.ConsentGuideHeading] = "Como controlar a privacidade";
            t[(int)TextKey.ConsentGuideBody] = "1. Chave global: use o botão Compart. no topo da grade de chefs ou [Network] ShareAppearances nas configurações.\n2. Por item: clique na tag Pers. de um chef ou no cadeado ao lado de um chapéu personalizado.\n3. prefer.txt: grava PRIVATE ao final da linha do chef e PRIVATE_HAT=<chapéu> (também editável manualmente).";
            t[(int)TextKey.ConsentToggleTitle] = "Compartilhar visuais personalizados públicos por padrão";
            t[(int)TextKey.ConsentToggleDescOff] = "Desligado: nenhum pacote será enviado (apenas correspondência local)";
            t[(int)TextKey.ConsentToggleDescOn] = "Ligado: compartilha chefs e chapéus públicos sem PRIVATE";
            t[(int)TextKey.ConsentConfirmOff] = "Confirmar (não enviar)";
            t[(int)TextKey.ConsentConfirmOn] = "Concordar e ativar envio";
            return t;
        }
    }
}
