using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using OC2DIYChef;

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
}
