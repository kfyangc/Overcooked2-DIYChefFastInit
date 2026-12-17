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

        // Arcade lobby player name menu
        LobbyChangeChef,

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

            t[(int)TextKey.LobbyChangeChef] = "CHANGE CHEF";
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

            t[(int)TextKey.LobbyChangeChef] = "切换厨师";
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

            t[(int)TextKey.LobbyChangeChef] = "切換廚師";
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

            t[(int)TextKey.LobbyChangeChef] = "シェフ変更";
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

            t[(int)TextKey.LobbyChangeChef] = "셰프 변경";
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

            t[(int)TextKey.LobbyChangeChef] = "CHANGER CHEF";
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

            t[(int)TextKey.LobbyChangeChef] = "CAMBIA CHEF";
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

            t[(int)TextKey.LobbyChangeChef] = "KOCH WECHSELN";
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

            t[(int)TextKey.LobbyChangeChef] = "CAMBIAR CHEF";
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

            t[(int)TextKey.LobbyChangeChef] = "СМЕНИТЬ ШЕФА";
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

            t[(int)TextKey.LobbyChangeChef] = "ZMIEŃ SZEFA";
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

            t[(int)TextKey.LobbyChangeChef] = "TROCAR CHEF";
            return t;
        }
    }
}
