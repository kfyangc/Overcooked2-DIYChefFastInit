using System;
using System.Threading;

namespace OC2DIYChef
{
    internal sealed class LegacyChefMigrationDialog
    {
        enum Step { Start, Checking, Offer, Waiting, Accepted, Copying, Complete, Report, Finished }
        readonly Func<LegacyChefMigration[]> discover;
        readonly Action refresh;
        volatile Step step;
        LegacyChefMigration[] choices;
        int selected, offer;
        Exception error;
        string backup;
        T17DialogBox question, progress;
        bool presented;

        internal bool Importing { get { return step == Step.Copying || step == Step.Complete; } }

        internal LegacyChefMigrationDialog(Func<LegacyChefMigration[]> discover, Action refresh)
        {
            this.discover = discover;
            this.refresh = refresh;
        }

        // Reserve the first-run dialog slot until the migration prompt is decided.
        internal bool Tick()
        {
            try { return Advance(); }
            catch (Exception ex)
            {
                DIYChefPlugin.Warn("Legacy chef dialog failed: " + ex);
                Shutdown();
                return false;
            }
        }

        void Run(Action work, Step next)
        {
            if (!ThreadPool.QueueUserWorkItem(delegate
            {
                try { work(); }
                catch (Exception ex) { error = ex; }
                if (step != Step.Finished) step = next;
            })) throw new InvalidOperationException("Cannot queue chef migration.");
        }

        internal void Shutdown()
        {
            bool waiting = step == Step.Waiting;
            step = Step.Finished;
            if (waiting && question != null && question.IsActive) question.Hide();
            question = null;
            if (progress != null && progress.IsActive) progress.Hide();
            progress = null;
        }

        bool Advance()
        {
            if (step == Step.Finished) return false;
            if (step == Step.Start)
            {
                step = Step.Checking;
                Run(() => choices = discover(), Step.Offer);
                return true;
            }
            if (step == Step.Checking || step == Step.Copying) return true;
            if (step == Step.Waiting)
            {
                // Queued native dialogs are initially inactive. A hidden dialog
                // that was already presented is a dismissal, never consent.
                if (question == null || (presented && !question.IsActive))
                {
                    step = Step.Finished;
                    return false;
                }
                presented |= question.IsActive;
                return true;
            }
            if (step == Step.Complete)
            {
                if (progress != null) progress.Hide();
                progress = null;
                if (error != null) DIYChefPlugin.Warn("Legacy chef migration failed: " + error);
                if (backup != null)
                {
                    DIYChefPlugin.Log("Imported legacy chefs. Original directory: " + backup);
                    refresh();
                }
                step = Step.Report;
                return true;
            }
            if (choices == null || choices.Length == 0)
            {
                if (error != null) DIYChefPlugin.Warn("Legacy chef detection failed: " + error);
                step = Step.Finished;
                return false;
            }
            if (ShareConsentDialog.IsOpen || T17DialogBoxManager.Instance == null || !ShareConsentDialog.CanPresent())
                return true;
            var box = T17DialogBoxManager.GetDialog(false);
            if (box == null) return true;
            var migration = choices[selected];
            if (step == Step.Accepted)
            {
                box.Initialize(I18n.Get(TextKey.MigrationTitle), I18n.Get(TextKey.MigrationProgress),
                    null, null, null, T17DialogBox.Symbols.Spinner, false, false, false);
                progress = box;
                box.Show();
                step = Step.Copying;
                Run(() => backup = migration.Import(), Step.Complete);
                return true;
            }
            if (step == Step.Report)
            {
                box.Initialize(I18n.Get(TextKey.MigrationTitle),
                    I18n.Get(backup == null ? TextKey.MigrationFailed : TextKey.MigrationDone),
                    "Text.Button.Okay", null, null, backup == null ? T17DialogBox.Symbols.Error : T17DialogBox.Symbols.Warning,
                    false, false, false);
                step = Step.Finished;
                box.Show();
                return true;
            }
            if (box.m_DeclineButton == null) { step = Step.Finished; return false; }
            int token = ++offer;
            bool multiple = choices.Length > 1;
            bool next = multiple && (box.m_CancelButton != null || selected < choices.Length - 1);
            string later = "\"" + I18n.Get(TextKey.MigrationLater) + "\"";
            string prompt = I18n.Format(TextKey.MigrationPrompt, (selected + 1) + "/" + choices.Length,
                "BepInEx/plugins/" + migration.RelativePath);
            box.Initialize(I18n.Get(TextKey.MigrationTitle), prompt, "\"" + I18n.Get(TextKey.MigrationAccept) + "\"",
                next ? "\"" + I18n.Get(TextKey.MigrationNext) + "\"" : later,
                multiple && box.m_CancelButton != null ? later : null, T17DialogBox.Symbols.Warning, false, false, false);
            // Native focus starts on Decline. A pooled dialog may be reused for another source.
            box.OnCancel = delegate { if (step == Step.Waiting && token == offer) step = Step.Finished; };
            box.OnDecline = delegate
            {
                if (step != Step.Waiting || token != offer) return;
                if (!next) { step = Step.Finished; return; }
                selected = (selected + 1) % choices.Length;
                step = Step.Offer;
            };
            box.OnConfirm = delegate { if (step == Step.Waiting && token == offer) step = Step.Accepted; };
            question = box;
            step = Step.Waiting;
            box.Show();
            presented = box.IsActive;
            return true;
        }
    }
}
