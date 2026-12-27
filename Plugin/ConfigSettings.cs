using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;

namespace OC2DIYChef
{
    // Standard duck-typed attributes recognized by BepInEx ConfigurationManager and OC2ModSettings.
    internal sealed class ConfigurationManagerAttributes
    {
        public string DispName;
        public string Category;
        public string Description;
        public int? Order;
        public bool? Browsable;
        public Func<object, string> ObjToStr;
        public Func<string, object> StrToObj;
    }

    internal sealed class ConfigSettings : IDisposable
    {
        internal const string PluginGuid = "dev.gua.overcooked.diychef";
        internal const string ModSettingsGuid = "com.ch3ngyz.plugin.overcooked2.modsettings";

        internal static readonly ConfigurationManagerAttributes HiddenTag = new ConfigurationManagerAttributes
        {
            Browsable = false
        };

        private struct LocaleMapping
        {
            internal readonly SupportedLanguages Language;
            internal readonly string Locale;

            internal LocaleMapping(SupportedLanguages language, string locale)
            {
                Language = language;
                Locale = locale;
            }
        }

        private static readonly LocaleMapping[] LocaleMappings =
        {
            new LocaleMapping(SupportedLanguages.English, "en"),
            new LocaleMapping(SupportedLanguages.French, "fr"),
            new LocaleMapping(SupportedLanguages.Italian, "it"),
            new LocaleMapping(SupportedLanguages.German, "de"),
            new LocaleMapping(SupportedLanguages.Spanish, "es"),
            new LocaleMapping(SupportedLanguages.Russian, "ru"),
            new LocaleMapping(SupportedLanguages.Brazilian, "pt-BR"),
            new LocaleMapping(SupportedLanguages.Polish, "pl"),
            new LocaleMapping(SupportedLanguages.Chinese, "zh-CN"),
            new LocaleMapping(SupportedLanguages.Japanese, "ja"),
            new LocaleMapping(SupportedLanguages.Korean, "ko"),
            new LocaleMapping(SupportedLanguages.ChineseTraditional, "zh-TW")
        };

        private sealed class BoundEntry
        {
            internal string Section;
            internal string Key;
            internal TextKey GroupText;
            internal TextKey NameText;
            internal TextKey DescText;
            internal ConfigurationManagerAttributes Attributes;
        }

        private readonly List<BoundEntry> entries = new List<BoundEntry>();
        private readonly Action<string> warn;
        private object modSettingsProvider;
        private IDisposable modSettingsLease;
        private SupportedLanguages? lastLanguage;

        internal ConfigSettings(Action<string> warn = null)
        {
            this.warn = warn;
        }

        private static string EscapeSegment(string value)
        {
            return value.Replace("~", "~0").Replace("/", "~1");
        }

        internal static string GroupKey(string category)
        {
            return "group/" + EscapeSegment(category);
        }

        internal static string ConfigNameKey(string section, string key)
        {
            return "config/" + EscapeSegment(section) + "/" + EscapeSegment(key);
        }

        internal static string ConfigDescKey(string section, string key)
        {
            return ConfigNameKey(section, key) + "/description";
        }

        internal ConfigEntry<ChefGridDensity> BindGridDensity(ConfigFile config)
        {
            const string section = "ChefSelection", key = "SinglePlayerDensity";
            // BepInEx parses enum names before it sees the UI's StrToObj.
            // Read the previous value as text without saving an intermediate
            // string entry or exposing retired enum members in the dropdown.
            bool save = config.SaveOnConfigSet;
            ConfigEntry<ChefGridDensity> entry;
            config.SaveOnConfigSet = false;
            try
            {
                var raw = config.Bind(section, key, "", new ConfigDescription("", null, HiddenTag));
                config.Remove(raw.Definition);
                entry = Bind(config, section, key, ChefGridDensity.Standard, null,
                    TextKey.ConfigGroupChefSelection, TextKey.ConfigGridDensityName, TextKey.ConfigGridDensityDesc,
                    15, FormatGridDensity, ParseGridDensity);
                if (!string.IsNullOrEmpty(raw.Value))
                {
                    try { entry.Value = (ChefGridDensity)ParseGridDensity(raw.Value); }
                    catch (FormatException error) { if (warn != null) warn(error.Message); }
                }
            }
            finally { config.SaveOnConfigSet = save; }
            if (save) config.Save();
            return entry;
        }

        internal static string FormatGridDensity(object value)
        {
            return FormatGridDensity(I18n.CurrentLanguage, value);
        }

        internal static string FormatGridDensity(SupportedLanguages language, object value)
        {
            if (!(value is ChefGridDensity))
            {
                return value == null ? string.Empty : value.ToString();
            }
            switch ((ChefGridDensity)value)
            {
                case ChefGridDensity.Spacious: return I18n.Get(language, TextKey.ConfigGridDensitySpacious);
                case ChefGridDensity.Cozy: return I18n.Get(language, TextKey.ConfigGridDensityCozy);
                default: return I18n.Get(language, TextKey.ConfigGridDensityStandard);
            }
        }

        internal static object ParseGridDensity(string text)
        {
            string trimmed = text == null ? string.Empty : text.Trim();
            if (trimmed.Length == 0)
            {
                throw new FormatException("ChefGridDensity value is empty.");
            }
            // The old 9x6 and 10x7 presets both map to the densest remaining grid.
            if (trimmed == "0" || trimmed == "1" ||
                trimmed.Equals("Comfortable", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("Compact", StringComparison.OrdinalIgnoreCase))
                return ChefGridDensity.Standard;
            try
            {
                ChefGridDensity parsed = (ChefGridDensity)Enum.Parse(typeof(ChefGridDensity), trimmed, true);
                if (Enum.IsDefined(typeof(ChefGridDensity), parsed)) return parsed;
            }
            catch
            {
            }
            var values = (ChefGridDensity[])Enum.GetValues(typeof(ChefGridDensity));
            for (int i = 0; i < I18n.AllLanguages.Length; i++)
            {
                SupportedLanguages language = I18n.AllLanguages[i];
                for (int j = 0; j < values.Length; j++)
                {
                    if (string.Equals(FormatGridDensity(language, values[j]), trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        return values[j];
                    }
                }
            }
            throw new FormatException("Unknown ChefGridDensity value: " + trimmed);
        }

        internal static string FormatRandomChefMode(object value)
        {
            return FormatRandomChefMode(I18n.CurrentLanguage, value);
        }

        internal static string FormatRandomChefMode(SupportedLanguages language, object value)
        {
            if (!(value is RandomChefMode))
            {
                return value == null ? string.Empty : value.ToString();
            }
            switch ((RandomChefMode)value)
            {
                case RandomChefMode.OnStartup:
                    return I18n.Get(language, TextKey.ConfigRandomChefStartup);
                case RandomChefMode.PerLevel:
                    return I18n.Get(language, TextKey.ConfigRandomChefPerLevel);
                default:
                    return I18n.Get(language, TextKey.ConfigRandomChefOff);
            }
        }

        internal static object ParseRandomChefMode(string text)
        {
            string trimmed = text == null ? string.Empty : text.Trim();
            if (trimmed.Length == 0)
            {
                throw new FormatException("RandomChefMode value is empty.");
            }
            try
            {
                RandomChefMode parsed = (RandomChefMode)Enum.Parse(typeof(RandomChefMode), trimmed, true);
                if (Enum.IsDefined(typeof(RandomChefMode), parsed)) return parsed;
            }
            catch
            {
            }
            RandomChefMode[] values = { RandomChefMode.Off, RandomChefMode.OnStartup, RandomChefMode.PerLevel };
            for (int i = 0; i < I18n.AllLanguages.Length; i++)
            {
                SupportedLanguages language = I18n.AllLanguages[i];
                for (int j = 0; j < values.Length; j++)
                {
                    if (string.Equals(FormatRandomChefMode(language, values[j]), trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        return values[j];
                    }
                }
            }
            throw new FormatException("Unknown RandomChefMode value: " + trimmed);
        }

        internal ConfigEntry<T> Bind<T>(
            ConfigFile config,
            string section,
            string key,
            T defaultValue,
            AcceptableValueBase acceptableValues,
            TextKey groupText,
            TextKey nameText,
            TextKey descText,
            int order,
            Func<object, string> formatter = null,
            Func<string, object> parser = null)
        {
            string englishDesc = I18n.Get(SupportedLanguages.English, descText);
            var attrs = new ConfigurationManagerAttributes
            {
                DispName = I18n.Get(SupportedLanguages.English, nameText),
                Category = section,
                Description = englishDesc,
                Order = order,
                ObjToStr = formatter,
                StrToObj = parser
            };
            entries.Add(new BoundEntry
            {
                Section = section,
                Key = key,
                GroupText = groupText,
                NameText = nameText,
                DescText = descText,
                Attributes = attrs
            });
            return config.Bind(section, key, defaultValue, new ConfigDescription(englishDesc, acceptableValues, attrs));
        }

        internal IDictionary<string, IDictionary<string, string>> BuildModSettingsTranslations()
        {
            var result = new Dictionary<string, IDictionary<string, string>>(StringComparer.Ordinal);
            for (int i = 0; i < LocaleMappings.Length; i++)
            {
                SupportedLanguages language = LocaleMappings[i].Language;
                string locale = LocaleMappings[i].Locale;
                var table = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    { "mod", I18n.Get(language, TextKey.ConfigModName) }
                };
                for (int j = 0; j < entries.Count; j++)
                {
                    BoundEntry entry = entries[j];
                    string groupKey = GroupKey(entry.Section);
                    if (!table.ContainsKey(groupKey))
                    {
                        table.Add(groupKey, I18n.Get(language, entry.GroupText));
                    }
                    table[ConfigNameKey(entry.Section, entry.Key)] = I18n.Get(language, entry.NameText);
                    table[ConfigDescKey(entry.Section, entry.Key)] = I18n.Get(language, entry.DescText);
                }
                result.Add(locale, table);
            }
            return result;
        }

        internal void SyncLanguage()
        {
            SyncLanguage(I18n.CurrentLanguage);
        }

        internal void SyncLanguage(SupportedLanguages language)
        {
            lastLanguage = language;
            bool modSettingsActive = modSettingsLease != null;
            for (int i = 0; i < entries.Count; i++)
            {
                BoundEntry entry = entries[i];
                entry.Attributes.DispName = I18n.Get(language, entry.NameText);
                entry.Attributes.Description = I18n.Get(language, entry.DescText);
                // OC2ModSettings resolves group translations from Metadata.Category. Keep the raw section key
                // stable while OC2ModSettings owns live translations; localize Category directly for other UIs.
                entry.Attributes.Category = modSettingsActive ? entry.Section : I18n.Get(language, entry.GroupText);
            }
        }

        internal void SyncIfLanguageChanged()
        {
            SupportedLanguages current = I18n.CurrentLanguage;
            if (!lastLanguage.HasValue || lastLanguage.Value != current)
            {
                SyncLanguage(current);
            }
        }

        internal bool TryConnectModSettings()
        {
            PluginInfo info;
            if (!Chainloader.PluginInfos.TryGetValue(ModSettingsGuid, out info) ||
                info == null || info.Instance == null)
            {
                ReleaseModSettings();
                SyncLanguage();
                return false;
            }
            return TryConnectModSettingsProvider(info.Instance);
        }

        internal bool TryConnectModSettingsProvider(object provider)
        {
            if (provider == null)
            {
                ReleaseModSettings();
                SyncLanguage();
                return false;
            }
            if (ReferenceEquals(provider, modSettingsProvider) && modSettingsLease != null)
            {
                return true;
            }
            ReleaseModSettings();
            try
            {
                Type type = provider.GetType();
                MethodInfo apiVersion = type.GetMethod("GetApiVersionV1", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
                MethodInfo status = type.GetMethod("GetStatusV1", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
                MethodInfo register = type.GetMethod(
                    "RegisterTranslationsV1",
                    BindingFlags.Instance | BindingFlags.Public,
                    null,
                    new[] { typeof(string), typeof(IDictionary<string, IDictionary<string, string>>) },
                    null);
                if (apiVersion == null || status == null || register == null)
                {
                    SyncLanguage();
                    return false;
                }
                object versionObj = apiVersion.Invoke(provider, null);
                if (!(versionObj is int) || (int)versionObj != 1)
                {
                    SyncLanguage();
                    return false;
                }
                if (!string.Equals(status.Invoke(provider, null) as string, "ready", StringComparison.Ordinal))
                {
                    SyncLanguage();
                    return false;
                }
                modSettingsLease = register.Invoke(provider, new object[] { PluginGuid, BuildModSettingsTranslations() }) as IDisposable;
                modSettingsProvider = modSettingsLease != null ? provider : null;
                SyncLanguage();
                return modSettingsLease != null;
            }
            catch (Exception error)
            {
                ReleaseModSettings();
                SyncLanguage();
                if (warn != null) warn("OC2ModSettings registration failed: " + error.Message);
                return false;
            }
        }

        private void ReleaseModSettings()
        {
            IDisposable lease = modSettingsLease;
            modSettingsLease = null;
            modSettingsProvider = null;
            if (lease == null) return;
            try { lease.Dispose(); }
            catch (Exception error)
            {
                if (warn != null) warn("OC2ModSettings lease dispose failed: " + error.Message);
            }
        }

        public void Dispose()
        {
            ReleaseModSettings();
        }
    }
}
