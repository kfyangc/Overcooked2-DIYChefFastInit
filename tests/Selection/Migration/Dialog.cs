using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using OC2DIYChef;

// Exercise the actual dialog through the game's show, confirm and dismiss callbacks.
sealed class T17DialogBox
{
    public enum Symbols { Warning, Spinner, Error }
    public delegate void DialogEvent();
    public DialogEvent OnConfirm, OnDecline, OnCancel;
    public object m_DeclineButton = new object();
    public object m_CancelButton = new object();
    public string Accept, Decline, Cancel, Message;
    public bool IsActive;
    public Symbols Symbol;
    public void Initialize(string title, string message, string accept, string decline, string cancel,
        Symbols symbol, bool localizeTitle, bool localizeMessage, bool pause)
    {
        if (localizeTitle || localizeMessage) throw new Exception("already localized strings");
        Accept = accept;
        Decline = decline;
        Cancel = cancel;
        Message = message;
        Symbol = symbol;
    }
    public void Show() { IsActive = true; T17DialogBoxManager.Visible = this; }
    public void Hide() { IsActive = false; T17DialogBoxManager.Visible = null; }
}

static class T17DialogBoxManager
{
    public static object Instance = new object();
    public static T17DialogBox Visible;
    public static T17DialogBox GetDialog(bool solo) { return new T17DialogBox(); }
}

namespace OC2DIYChef
{
    static class ShareConsentDialog
    {
        public static bool Ready;
        public static bool IsOpen { get; set; }
        public static bool CanPresent() { return Ready && T17DialogBoxManager.Visible == null; }
    }

    static class DIYChefPlugin
    {
        public static void Log(string message) { }
        public static void Warn(string message) { Console.Error.WriteLine(message); }
    }

    enum SupportedLanguages
    {
        English, Chinese, ChineseTraditional, Japanese, Korean, French,
        Italian, German, Spanish, Russian, Polish, Brazilian
    }
    static class Localization
    {
        public static SupportedLanguages GetLanguage() { return SupportedLanguages.English; }
    }
}

static partial class Regression
{
    static T17DialogBox WaitForPrompt(LegacyChefMigrationDialog controller)
    {
        var timer = Stopwatch.StartNew();
        while (timer.ElapsedMilliseconds < 5000)
        {
            controller.Tick();
            var box = T17DialogBoxManager.Visible;
            if (box != null && box.Symbol != T17DialogBox.Symbols.Spinner) return box;
            Thread.Sleep(1);
        }
        throw new Exception("migration prompt timeout");
    }

    static void DeclineOrCancel()
    {
        foreach (bool cancel in new[] { false, true })
        using (var game = new Installation())
        {
            string file = Put(game.Old, "prefer.txt", "Chef_Buck");
            ShareConsentDialog.Ready = false;
            var dialog = new LegacyChefMigrationDialog(game.Candidates, () => { throw new Exception("unexpected reload"); });
            dialog.Tick();
            Check(T17DialogBoxManager.Visible == null, "no prompt while the main menu is unavailable");
            ShareConsentDialog.Ready = true;
            var prompt = WaitForPrompt(dialog);
            Check(prompt.Accept == "\"Migrate\"" && prompt.Decline == "\"Later\"",
                "the native dialog has distinct localized choices");
            prompt.Hide();
            if (cancel) prompt.OnCancel(); else prompt.OnDecline();
            prompt.OnConfirm();
            Check(!dialog.Tick() && T17DialogBoxManager.Visible == null && File.Exists(file) &&
                !File.Exists(Path.Combine(game.Current, "prefer.txt")) &&
                !Directory.Exists(Path.Combine(game.Root, "BepInEx/plugin-backups")),
                "declining or cancelling neither writes files nor repeats the prompt this session");
        }
    }

    static void ConfirmAndRefresh()
    {
        foreach (bool blocked in new[] { false, true })
        using (var game = new Installation())
        {
            string file = Put(game.Old, "prefer.txt", "Chef_Buck");
            string current = Path.Combine(game.Current, "prefer.txt");
            int refreshed = 0, main = Thread.CurrentThread.ManagedThreadId;
            ShareConsentDialog.Ready = true;
            var dialog = new LegacyChefMigrationDialog(game.Candidates, () =>
            {
                Check(Thread.CurrentThread.ManagedThreadId == main && File.ReadAllText(current) == "Chef_Buck",
                    "refresh on the game thread only after the complete list has been published");
                refreshed++;
            });
            var offer = WaitForPrompt(dialog);
            Check(File.Exists(file) && !File.Exists(current), "nothing published until the player accepts");
            if (blocked) File.WriteAllText(current, "Chef_Fox");
            offer.Hide();
            offer.OnConfirm();
            offer.OnConfirm();
            var outcome = WaitForPrompt(dialog);
            if (blocked)
            {
                Check(refreshed == 0 && File.Exists(file) && File.ReadAllText(current) == "Chef_Fox" &&
                    outcome.Message == I18n.Get(TextKey.MigrationFailed), "a new list appearing during confirmation wins");
            }
            else
            {
                Check(refreshed == 1 && outcome.Message == I18n.Get(TextKey.MigrationDone) && !File.Exists(file),
                    "successful import refreshes the catalog once and presents the result");
            }
            outcome.Hide();
            Check(!dialog.Tick(), "sharing prompt can proceed after migration");
        }
    }

    static void InterruptedDialog()
    {
        using (var game = new Installation())
        {
            string source = Put(game.Old, "prefer.txt", "Chef_Buck");
            ShareConsentDialog.Ready = true;
            var dialog = new LegacyChefMigrationDialog(game.Candidates, () => { throw new Exception("unexpected refresh"); });
            var offer = WaitForPrompt(dialog);
            offer.Hide(); // the front end can tear down a dialog without raising a button event
            Check(!dialog.Tick(), "an externally dismissed prompt releases the first-run dialog slot");
            offer.OnConfirm();
            Check(!dialog.Tick() && File.Exists(source), "an obsolete prompt can no longer start a migration");
            var next = new LegacyChefMigrationDialog(game.Candidates, () => { throw new Exception("unexpected refresh"); });
            var second = WaitForPrompt(next);
            next.Shutdown();
            Check(T17DialogBoxManager.Visible == null && File.Exists(source) && !second.IsActive,
                "closing the plugin dismisses its pending prompt without importing");
        }
    }

    static void PickOneDirectory()
    {
        using (var game = new Installation())
        {
            var first = Put(game.Plugins, "A/prefer.txt", "Chef_Buck");
            var second = Put(game.Plugins, "B/C/prefer.txt", "Chef_Gertie");
            ShareConsentDialog.Ready = true;
            var dialog = new LegacyChefMigrationDialog(game.Candidates, () => { });
            var a = WaitForPrompt(dialog);
            Check(a.Message.Contains("BepInEx/plugins/A") && a.Message.Contains("1/2") &&
                a.Decline == "\"Next\"" && a.Cancel == "\"Later\"",
                "multiple candidates show the path and a separate cancel choice");
            a.Hide();
            a.OnDecline();
            var b = WaitForPrompt(dialog);
            Check(b.Message.Contains("BepInEx/plugins/B/C") && b.Message.Contains("2/2") &&
                File.Exists(first) && File.Exists(second), "browsing sources never imports them");
            a.OnConfirm();
            dialog.Tick();
            Check(T17DialogBoxManager.Visible == b, "late input from an earlier candidate cannot start a migration");
            b.Hide();
            b.OnConfirm();
            var result = WaitForPrompt(dialog);
            Check(result.Message == I18n.Get(TextKey.MigrationDone) && File.Exists(first) && !File.Exists(second) &&
                File.ReadAllText(Path.Combine(game.Current, "prefer.txt")) == "Chef_Gertie",
                "only the explicitly selected list moves");
            result.Hide();
        }
    }
}
