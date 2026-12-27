using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using OC2DIYChef;

namespace BepInEx
{
    public sealed class PluginInfo
    {
        public object Instance { get; set; }
    }
}

namespace BepInEx.Bootstrap
{
    public static class Chainloader
    {
        public static readonly Dictionary<string, PluginInfo> PluginInfos = new Dictionary<string, PluginInfo>();
    }
}

namespace BepInEx.Configuration
{
    public class AcceptableValueBase { }
    public sealed class AcceptableValueRange<T> : AcceptableValueBase where T : IComparable
    {
        public T MinValue { get; private set; }
        public T MaxValue { get; private set; }
        public AcceptableValueRange(T minValue, T maxValue) { MinValue = minValue; MaxValue = maxValue; }
    }
    public sealed class ConfigDescription
    {
        public string Description { get; private set; }
        public AcceptableValueBase AcceptableValues { get; private set; }
        public object[] Tags { get; private set; }
        public ConfigDescription(string description, AcceptableValueBase acceptableValues = null, params object[] tags)
        {
            Description = description;
            AcceptableValues = acceptableValues;
            Tags = tags;
        }
    }
    public sealed class ConfigEntry<T>
    {
        public string Section { get; set; }
        public string Key { get; set; }
        public string Definition { get { return Section + "/" + Key; } }
        public T Value { get; set; }
        public ConfigDescription Description { get; set; }
    }
    public sealed class ConfigFile
    {
        readonly Dictionary<string, object> values = new Dictionary<string, object>();
        public bool SaveOnConfigSet { get; set; } = true;
        public int Saves { get; private set; }
        public void Save() { Saves++; }
        public bool Remove(string definition) { return values.Remove(definition); }
        public ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, ConfigDescription configDescription)
        {
            string id = section + "/" + key;
            if (!values.ContainsKey(id))
            {
                values[id] = new ConfigEntry<T>
                {
                    Section = section,
                    Key = key,
                    Value = defaultValue,
                    Description = configDescription
                };
            }
            return (ConfigEntry<T>)values[id];
        }
    }
}

public enum SupportedLanguages
{
    English,
    French,
    Italian,
    German,
    Spanish,
    Russian,
    Chinese,
    ChineseTraditional,
    Japanese,
    Korean,
    Polish,
    Brazilian
}

public static class Localization
{
    public static SupportedLanguages StubLanguage = SupportedLanguages.English;
    public static bool ThrowOnGetLanguage;

    public static SupportedLanguages GetLanguage()
    {
        if (ThrowOnGetLanguage) throw new InvalidOperationException("simulated game localization failure");
        return StubLanguage;
    }
}

internal static class I18nRegression
{
    private static int assertions;

    private static int Main()
    {
        VerifyUtf8Bom();
        VerifyAllLanguagesAndKeys();
        VerifyTraditionalChineseDistinct();
        VerifyLanguageResolutionAndFallback();
        VerifyFontCandidates();
        VerifyConfigSettings();
        Console.WriteLine("I18nRegression PASSED (" + assertions + " assertions)");
        return 0;
    }

    private static void Assert(bool condition, string message)
    {
        assertions++;
        if (!condition) throw new Exception("Assertion failed: " + message);
    }

    private static void VerifyUtf8Bom()
    {
        string i18nPath = null;
        DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "Infrastructure", "I18n.cs");
            if (File.Exists(candidate))
            {
                i18nPath = candidate;
                break;
            }
            dir = dir.Parent;
        }
        Assert(i18nPath != null && File.Exists(i18nPath), "Infrastructure/I18n.cs not found above " + AppContext.BaseDirectory);
        byte[] bytes = File.ReadAllBytes(i18nPath);
        Assert(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
            "Infrastructure/I18n.cs must retain UTF-8 BOM for net35 csc");
    }

    private static void VerifyAllLanguagesAndKeys()
    {
        Assert(I18n.AllLanguages.Length == 12, "Expected 12 supported languages");
        int keyCount = (int)TextKey.Count;
        Assert(keyCount >= 25, "Expected full TextKey inventory");

        Regex placeholderRegex = new Regex(@"\{(\d+)\}", RegexOptions.Compiled);

        for (int k = 0; k < keyCount; k++)
        {
            TextKey key = (TextKey)k;
            string en = I18n.Get(SupportedLanguages.English, key);
            Assert(!string.IsNullOrEmpty(en), "English missing key " + key);
            HashSet<int> enPlaceholders = ExtractPlaceholders(placeholderRegex, en, SupportedLanguages.English, key);

            int maxIndex = -1;
            foreach (int idx in enPlaceholders)
                if (idx > maxIndex) maxIndex = idx;
            object[] sampleArgs = new object[maxIndex + 1];
            for (int i = 0; i < sampleArgs.Length; i++)
                sampleArgs[i] = "ARG_" + i;

            foreach (SupportedLanguages lang in I18n.AllLanguages)
            {
                string val = I18n.Get(lang, key);
                Assert(!string.IsNullOrEmpty(val), lang + " missing key " + key);
                Assert(val.IndexOf('\uFFFD') < 0, lang + " contains replacement char for " + key);

                HashSet<int> langPlaceholders = ExtractPlaceholders(placeholderRegex, val, lang, key);
                Assert(enPlaceholders.SetEquals(langPlaceholders),
                    "Placeholder mismatch for " + lang + "." + key + ": en=" + en + " vs " + val);

                string formatted = I18n.Format(lang, key, sampleArgs);
                for (int i = 0; i < sampleArgs.Length; i++)
                    Assert(formatted.IndexOf("ARG_" + i, StringComparison.Ordinal) >= 0,
                        "Formatted output missing ARG_" + i + " for " + lang + "." + key);
            }
        }
    }

    private static HashSet<int> ExtractPlaceholders(Regex regex, string pattern, SupportedLanguages lang, TextKey key)
    {
        int open = 0;
        for (int i = 0; i < pattern.Length; i++)
        {
            if (pattern[i] == '{') open++;
            else if (pattern[i] == '}') open--;
            Assert(open >= 0 && open <= 1, "Unbalanced braces in " + lang + "." + key + ": " + pattern);
        }
        Assert(open == 0, "Unclosed brace in " + lang + "." + key + ": " + pattern);

        HashSet<int> set = new HashSet<int>();
        foreach (Match m in regex.Matches(pattern))
            set.Add(int.Parse(m.Groups[1].Value));
        return set;
    }

    private static void VerifyTraditionalChineseDistinct()
    {
        int different = 0;
        for (int k = 0; k < (int)TextKey.Count; k++)
        {
            TextKey key = (TextKey)k;
            if (I18n.Get(SupportedLanguages.Chinese, key) != I18n.Get(SupportedLanguages.ChineseTraditional, key))
                different++;
        }
        Assert(different >= 20, "ChineseTraditional should be independently translated (diff=" + different + ")");
    }

    private static void VerifyLanguageResolutionAndFallback()
    {
        I18n.LanguageOverride = null;
        Localization.ThrowOnGetLanguage = false;
        Localization.StubLanguage = SupportedLanguages.Japanese;
        Assert(I18n.CurrentLanguage == SupportedLanguages.Japanese, "Follows game language dynamically");

        Localization.StubLanguage = SupportedLanguages.Polish;
        Assert(I18n.CurrentLanguage == SupportedLanguages.Polish, "Tracks live game language changes");

        I18n.LanguageOverride = SupportedLanguages.Korean;
        Assert(I18n.CurrentLanguage == SupportedLanguages.Korean, "LanguageOverride overrides game language for tests");

        I18n.LanguageOverride = null;
        Localization.ThrowOnGetLanguage = true;
        Assert(I18n.CurrentLanguage == SupportedLanguages.English, "Exception in Localization.GetLanguage falls back to English");
        Localization.ThrowOnGetLanguage = false;

        Assert(I18n.Get((SupportedLanguages)999, TextKey.LobbyChangeChef) == "CHANGE CHEF",
            "Unknown language enum falls back to English");
        Assert(I18n.Get(SupportedLanguages.English, TextKey.Count) == string.Empty,
            "Out-of-range key returns empty string");
    }

    private static void VerifyFontCandidates()
    {
        foreach (SupportedLanguages lang in I18n.AllLanguages)
        {
            string[] fonts = I18n.GetUiOsFontCandidates(lang);
            Assert(fonts != null && fonts.Length > 0, lang + " OS font candidates empty");
        }
        Assert(Array.IndexOf(I18n.GetUiOsFontCandidates(SupportedLanguages.Chinese), "Microsoft YaHei") >= 0,
            "Simplified Chinese prefers Microsoft YaHei");
        Assert(Array.IndexOf(I18n.GetUiOsFontCandidates(SupportedLanguages.ChineseTraditional), "Microsoft JhengHei") >= 0,
            "Traditional Chinese prefers Microsoft JhengHei");
        Assert(Array.IndexOf(I18n.GetUiOsFontCandidates(SupportedLanguages.Japanese), "Meiryo") >= 0,
            "Japanese includes Meiryo");
        Assert(Array.IndexOf(I18n.GetUiOsFontCandidates(SupportedLanguages.Korean), "Malgun Gothic") >= 0,
            "Korean includes Malgun Gothic");
    }

    private sealed class FakeLease : IDisposable
    {
        public bool Disposed;
        public void Dispose() { Disposed = true; }
    }

    private sealed class FakeModSettingsProvider
    {
        public int ApiVersion = 1;
        public string Status = "ready";
        public string LastOwnerGuid;
        public IDictionary<string, IDictionary<string, string>> LastTranslations;
        public FakeLease LastLease;

        public int GetApiVersionV1() { return ApiVersion; }
        public string GetStatusV1() { return Status; }
        public IDisposable RegisterTranslationsV1(string ownerGuid, IDictionary<string, IDictionary<string, string>> translations)
        {
            LastOwnerGuid = ownerGuid;
            LastTranslations = translations;
            LastLease = new FakeLease();
            return LastLease;
        }
    }

    private static void VerifyConfigSettings()
    {
        Assert(ConfigSettings.HiddenTag != null && ConfigSettings.HiddenTag.Browsable == false,
            "HiddenTag must hide internal config keys with Browsable = false");

        var config = new ConfigFile();
        var warnings = new List<string>();
        var settings = new ConfigSettings(msg => warnings.Add(msg));

        var gridEntry = settings.Bind(
            config,
            "ChefSelection",
            "GridEnabled",
            true,
            null,
            TextKey.ConfigGroupChefSelection,
            TextKey.ConfigGridEnabledName,
            TextKey.ConfigGridEnabledDesc,
            20);
        var densityEntry = settings.BindGridDensity(config);
        Assert(densityEntry.Value == ChefGridDensity.Standard && config.SaveOnConfigSet && config.Saves == 1,
            "new installations use the standard grid and persist only the final enum binding");
        var uploadEntry = settings.Bind(
            config,
            "Network",
            "MaxUploadKiBps",
            1024,
            new AcceptableValueRange<int>(32, 8192),
            TextKey.ConfigGroupNetwork,
            TextKey.ConfigMaxUploadKiBpsName,
            TextKey.ConfigMaxUploadKiBpsDesc,
            10);

        Assert(gridEntry.Description.Description == I18n.Get(SupportedLanguages.English, TextKey.ConfigGridEnabledDesc),
            "GridEnabled .cfg description must stay English");
        Assert(densityEntry.Description.Description == I18n.Get(SupportedLanguages.English, TextKey.ConfigGridDensityDesc),
            "SinglePlayerDensity .cfg description must stay English");
        Assert(uploadEntry.Description.Description == I18n.Get(SupportedLanguages.English, TextKey.ConfigMaxUploadKiBpsDesc),
            "MaxUploadKiBps .cfg description must stay English");
        Assert(uploadEntry.Description.AcceptableValues is AcceptableValueRange<int>,
            "MaxUploadKiBps must expose AcceptableValueRange<int>");

        // Verify 12-language enum round-trip reversibility.
        var densityValues = (ChefGridDensity[])Enum.GetValues(typeof(ChefGridDensity));
        Assert(densityValues.Length == 3 && densityValues[0] == ChefGridDensity.Spacious &&
            densityValues[1] == ChefGridDensity.Cozy && densityValues[2] == ChefGridDensity.Standard,
            "only three current presets appear in increasing row order");
        foreach (string value in new[] { "Comfortable", "Compact", "0", "1", "Spacious", "Cozy", "Standard" })
        {
            var old = new ConfigFile { SaveOnConfigSet = false };
            old.Bind("ChefSelection", "SinglePlayerDensity", value, null);
            var migrated = new ConfigSettings().BindGridDensity(old);
            var expected = value == "Spacious" ? ChefGridDensity.Spacious :
                value == "Cozy" ? ChefGridDensity.Cozy : ChefGridDensity.Standard;
            Assert(migrated.Value == expected && !old.SaveOnConfigSet && old.Saves == 0,
                "restore or migrate density without changing the save policy: " + value);
        }
        string[] chinese = { "宽松 (6×4)", "舒适 (7×5)", "标准 (9×6)" };
        foreach (ChefGridDensity value in densityValues)
        {
            var layout = new ChefGridPanelLayout(0, 1, value);
            string dimensions = "(" + layout.Columns + "×" + layout.Rows + ")";
            Assert(ConfigSettings.FormatGridDensity(SupportedLanguages.Chinese, value) == chinese[layout.Rows - 4],
                "Chinese density names must match the actual layout");
            Assert((ChefGridDensity)ConfigSettings.ParseGridDensity(value.ToString()) == value,
                "ParseGridDensity must accept raw enum name " + value);
            foreach (SupportedLanguages lang in I18n.AllLanguages)
            {
                string label = ConfigSettings.FormatGridDensity(lang, value);
                Assert(label.EndsWith(dimensions, StringComparison.Ordinal), "Wrong grid size for " + lang + "." + value);
                Assert((ChefGridDensity)ConfigSettings.ParseGridDensity(label) == value,
                    "ParseGridDensity must round-trip " + lang + "." + value + " (" + label + ")");
            }
        }

        var gridAttrs = gridEntry.Description.Tags[0] as ConfigurationManagerAttributes;
        var densityAttrs = densityEntry.Description.Tags[0] as ConfigurationManagerAttributes;
        var uploadAttrs = uploadEntry.Description.Tags[0] as ConfigurationManagerAttributes;
        Assert(gridAttrs != null && densityAttrs != null && uploadAttrs != null, "Public entries must attach ConfigurationManagerAttributes");
        Assert(gridAttrs.Order == 20 && densityAttrs.Order == 15 && uploadAttrs.Order == 10, "Order should follow descending priority");
        Assert(densityAttrs.ObjToStr != null && densityAttrs.StrToObj != null, "Enum entry must provide ObjToStr/StrToObj");

        // Without OC2ModSettings: Category is localized for ConfigurationManager.
        Chainloader.PluginInfos.Clear();
        I18n.LanguageOverride = SupportedLanguages.Chinese;
        Assert(!settings.TryConnectModSettings(), "TryConnectModSettings returns false when OC2ModSettings is absent");
        Assert(gridAttrs.Category == I18n.Get(SupportedLanguages.Chinese, TextKey.ConfigGroupChefSelection),
            "Without OC2ModSettings, Category should localize to active language");
        Assert(gridAttrs.DispName == I18n.Get(SupportedLanguages.Chinese, TextKey.ConfigGridEnabledName),
            "DispName should localize to active language");

        // With OC2ModSettings: Category must stay raw English Section to prevent key drift.
        var provider = new FakeModSettingsProvider();
        Chainloader.PluginInfos[ConfigSettings.ModSettingsGuid] = new PluginInfo { Instance = provider };
        Assert(settings.TryConnectModSettings(), "TryConnectModSettings connects to ready v1 provider");
        Assert(provider.LastOwnerGuid == ConfigSettings.PluginGuid, "Owner GUID matches plugin GUID");
        Assert(gridAttrs.Category == "ChefSelection" && uploadAttrs.Category == "Network",
            "With OC2ModSettings connected, Category must stay raw English Section");

        I18n.LanguageOverride = SupportedLanguages.Japanese;
        settings.SyncIfLanguageChanged();
        Assert(gridAttrs.Category == "ChefSelection" && uploadAttrs.Category == "Network",
            "Language switch with OC2ModSettings must not drift Category away from raw Section");
        Assert(gridAttrs.DispName == I18n.Get(SupportedLanguages.Japanese, TextKey.ConfigGridEnabledName),
            "DispName updates on live language change");

        string[] expectedLocales = { "en", "fr", "it", "de", "es", "ru", "pt-BR", "pl", "zh-CN", "ja", "ko", "zh-TW" };
        Assert(provider.LastTranslations.Count == expectedLocales.Length, "Exports all 12 standard locales");
        foreach (string locale in expectedLocales)
        {
            Assert(provider.LastTranslations.ContainsKey(locale), "Missing locale " + locale);
            var table = provider.LastTranslations[locale];
            string[] requiredKeys =
            {
                "mod",
                "group/ChefSelection",
                "group/Network",
                "config/ChefSelection/GridEnabled",
                "config/ChefSelection/GridEnabled/description",
                "config/ChefSelection/SinglePlayerDensity",
                "config/ChefSelection/SinglePlayerDensity/description",
                "config/Network/MaxUploadKiBps",
                "config/Network/MaxUploadKiBps/description"
            };
            foreach (string key in requiredKeys)
            {
                Assert(table.ContainsKey(key) && !string.IsNullOrEmpty(table[key]) && table[key].Trim().Length > 0,
                    "Missing or blank translation " + locale + "." + key);
            }
        }

        settings.Dispose();
        Assert(provider.LastLease != null && provider.LastLease.Disposed, "Dispose must release OC2ModSettings lease");
        Assert(warnings.Count == 0, "Expected no warnings during healthy ConfigSettings lifecycle");

        // Verify 12-language round-trip for RandomChefMode formatter & parser.
        RandomChefMode[] randomModes = { RandomChefMode.Off, RandomChefMode.OnStartup, RandomChefMode.PerLevel };
        foreach (SupportedLanguages lang in I18n.AllLanguages)
        {
            foreach (RandomChefMode mode in randomModes)
            {
                string label = ConfigSettings.FormatRandomChefMode(lang, mode);
                Assert(!string.IsNullOrEmpty(label), "Blank RandomChefMode label for " + lang + "." + mode);
                Assert((RandomChefMode)ConfigSettings.ParseRandomChefMode(label) == mode,
                    "RandomChefMode parse mismatch for " + lang + "." + mode + " (" + label + ")");
                Assert((RandomChefMode)ConfigSettings.ParseRandomChefMode(mode.ToString()) == mode,
                    "RandomChefMode raw enum parse mismatch for " + mode);
            }
        }

        Chainloader.PluginInfos.Clear();
        I18n.LanguageOverride = null;
    }
}
