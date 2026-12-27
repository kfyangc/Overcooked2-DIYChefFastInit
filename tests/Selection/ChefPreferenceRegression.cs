using System;
using System.IO;
using OC2DIYChef;

static class ChefPreferenceRegression
{
    static int checks;
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }

    static void Main()
    {
        var parsed = ChefPreferenceDocument.Parse("# note\r\n// note\n\tChef_Fox\tHAT=Festive\nChef_Cat HAT=Baseball\nChef_Fox HAT=None\n00-狐狸 HAT=巫师帽\nLOBBYSWITCHCHEF=TRUE\n");
        Check(parsed.Chefs.Length == 3 && parsed.Chefs[0].Key == "Chef_Fox" && parsed.Chefs[1].Key == "Chef_Cat" &&
            parsed.Chefs[2].Key == "00-狐狸", "comments, whitespace and duplicate names preserve the first occurrence and file order");
        Check(parsed.Chefs[0].Value == "Santa" && parsed.Chefs[1].Value == "Baseballcap" && parsed.Chefs[2].Value == "巫师帽",
            "legacy hat aliases and Unicode names keep the original preference format");
        Check(parsed.LobbySwitch && !ChefPreferenceDocument.Parse("LOBBYSWITCHCHEF=FALSE").LobbySwitch,
            "the lobby switch directive is configuration rather than a chef entry");
        Check(ChefPreferenceDocument.Parse("Chef_Fox\nChef_Cat HAT=None").Chefs[0].Value == "" &&
            ChefPreferenceDocument.Parse("").Chefs.Length == 0, "missing hats and empty files have their established defaults");

        string directory = Path.Combine(Path.GetTempPath(), "DIYChefPreference-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "prefer.txt"), legacy = path + ".txt";
        try
        {
            var file = new ChefPreferenceFile(directory);
            ChefPreferenceDocument document;
            Check(file.TryRead(0, out document) && document.Chefs.Length == 0, "missing preferences start with the official-roster fallback");
            File.WriteAllText(legacy, "Chef_Cat");
            Check(!file.TryRead(4.99, out document), "changes are not polled before five unscaled seconds");
            Check(file.TryRead(5, out document) && document.Chefs[0].Key == "Chef_Cat", "the legacy prefer.txt.txt name remains supported");
            File.WriteAllText(path, "Chef_Fox HAT=Santa");
            Check(file.TryRead(10, out document) && document.Chefs[0].Key == "Chef_Fox", "prefer.txt takes precedence when it appears");
            DateTime timestamp = File.GetLastWriteTimeUtc(path);
            long length = new FileInfo(path).Length;
            File.WriteAllText(path, "Chef_Cat HAT=Fancy");
            File.SetLastWriteTimeUtc(path, timestamp);
            Check(new FileInfo(path).Length == length && file.TryRead(15, out document) && document.Chefs[0].Value == "Fancy",
                "same-size edits with unchanged timestamps are detected by content");
            Check(!file.TryRead(20, out document) && document == null, "unchanged files do not rebuild registrations or UI");
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                bool locked = false;
                try { file.TryRead(25, out document); }
                catch (IOException) { locked = true; }
                Check(locked, "an editor lock reports an IO failure without publishing an empty configuration");
            }
            File.WriteAllText(path, "Chef_Fox HAT=None");
            Check(!file.TryRead(29.9, out document), "failed reads still obey the five-second retry interval");
            Check(file.TryRead(30, out document) && document.Chefs[0].Value == "None", "unlocking the file permits the next poll to apply its update");
            file.RetryNextCheck();
            Check(!file.TryRead(34.9, out document) && file.TryRead(35, out document),
                "failed registration can retry unchanged content on the next scheduled check");
            File.Delete(path);
            Check(file.TryRead(40, out document) && document.Chefs[0].Key == "Chef_Cat", "deleting the primary file falls back to the legacy file");
            File.Delete(legacy);
            Check(file.TryRead(45, out document) && document.Chefs.Length == 0, "deleting both files updates the list to the official fallback");
            File.WriteAllText(path, "Chef_Fox\nChef_Cat HAT=None\nLOBBYSWITCHCHEF=TRUE");
            Check(file.TryRead(50, out document) && document.Chefs.Length == 2 && document.LobbySwitch,
                "recreating preferences after deletion updates the roster and lobby flag");

            var privParsed = ChefPreferenceDocument.Parse(
                "# comment\r\n00-Fox HAT=巫师帽 PRIVATE\r\n01-Cat private HAT=Festive\r\n02-Dog\r\nPRIVATE_HAT=巫师帽\r\nPRIVATE_HAT=Hat_Crown\r\nPRIVATE_HAT=Santa\r\n");
            Check(privParsed.Chefs.Length == 3 &&
                privParsed.Chefs[0].Value == "巫师帽" && privParsed.Chefs[1].Value == "Santa" &&
                privParsed.PrivateChefs.Contains("00-Fox") && privParsed.PrivateChefs.Contains("01-Cat") &&
                !privParsed.PrivateChefs.Contains("02-Dog"),
                "PRIVATE markers parse cleanly in any token order without disturbing hats");
            Check(privParsed.PrivateHats.Contains("巫师帽") && privParsed.PrivateHats.Contains("Crown") &&
                !privParsed.PrivateHats.Contains("Santa"),
                "PRIVATE_HAT directives normalize prefixes and ignore native hats");

            string sample = "# keep comment\r\n00-Fox HAT=巫师帽\r\n01-Cat\r\nLOBBYSWITCHCHEF=TRUE\r\n";
            bool changed;
            string addedChef = ChefPreferenceDocument.SetChefPrivateInText(sample, "00-fox", true, out changed);
            Check(changed && addedChef == "# keep comment\r\n00-Fox HAT=巫师帽 PRIVATE\r\n01-Cat\r\nLOBBYSWITCHCHEF=TRUE\r\n",
                "adding chef PRIVATE appends cleanly at line end preserving comments, hats and CRLF");
            string addedAgain = ChefPreferenceDocument.SetChefPrivateInText(addedChef, "00-Fox", true, out changed);
            Check(!changed && addedAgain == addedChef, "re-enabling chef PRIVATE is idempotent");
            string removedChef = ChefPreferenceDocument.SetChefPrivateInText(addedChef, "00-Fox", false, out changed);
            Check(changed && removedChef == sample, "removing chef PRIVATE restores original line cleanly");

            string addedHat = ChefPreferenceDocument.SetHatPrivateInText(sample, "Hat_巫师帽", true, out changed);
            Check(changed && addedHat.EndsWith("PRIVATE_HAT=巫师帽\r\n"),
                "adding hat PRIVATE appends PRIVATE_HAT directive preserving CRLF");
            string addedHat2 = ChefPreferenceDocument.SetHatPrivateInText(addedHat, "Crown", true, out changed);
            Check(changed && ChefPreferenceDocument.Parse(addedHat2).PrivateHats.Count == 2,
                "adding a second PRIVATE_HAT groups cleanly");
            string removedHat = ChefPreferenceDocument.SetHatPrivateInText(addedHat2, "巫师帽", false, out changed);
            Check(changed && !ChefPreferenceDocument.Parse(removedHat).PrivateHats.Contains("巫师帽") &&
                ChefPreferenceDocument.Parse(removedHat).PrivateHats.Contains("Crown"),
                "removing one PRIVATE_HAT keeps other directives intact");

            File.WriteAllText(path, sample, new System.Text.UTF8Encoding(true));
            Check(file.TryRead(55, out document) && !document.PrivateChefs.Contains("00-Fox"),
                "loaded file with BOM starts public");
            Check(file.TryUpdateChefPrivate("00-Fox", true, out document) && document.PrivateChefs.Contains("00-Fox"),
                "TryUpdateChefPrivate persists PRIVATE to prefer.txt");
            byte[] rawAfter = File.ReadAllBytes(path);
            Check(rawAfter.Length >= 3 && rawAfter[0] == 0xEF && rawAfter[1] == 0xBB && rawAfter[2] == 0xBF,
                "in-place edit preserves UTF-8 BOM");
            Check(!file.TryRead(60, out document), "self-written privacy update does not trigger redundant reload on next poll");
            Check(file.TryUpdateHatPrivate("巫师帽", true, out document) && document.PrivateHats.Contains("巫师帽"),
                "TryUpdateHatPrivate persists PRIVATE_HAT to prefer.txt");
            Check(!file.TryRead(65, out document), "self-written hat privacy update keeps poll cache synchronized");
            Check(file.TryUpdateChefPrivate("00-Fox", false, out document) && !document.PrivateChefs.Contains("00-Fox"),
                "TryUpdateChefPrivate clears PRIVATE cleanly");
            Check(file.TryUpdateHatPrivate("巫师帽", false, out document) && !document.PrivateHats.Contains("巫师帽"),
                "TryUpdateHatPrivate removes PRIVATE_HAT cleanly");

            string start = "# note\r\nA\r\nB HAT=Fancy PRIVATE EXTRA\r\nPRIVATE_HAT=Mine\r\n";
            string moved = ChefPreferenceDocument.Edit(start, "B", "A", null, false, null);
            Check(moved == "# note\r\nB HAT=Fancy PRIVATE EXTRA\r\nA\r\nPRIVATE_HAT=Mine\r\n", "move whole row");
            string off = ChefPreferenceDocument.Edit(moved, "B", null, null, true, null);
            Check(ChefPreferenceDocument.Parse(off).Chefs.Length == 1, "disable");
            string on = ChefPreferenceDocument.Edit(off, "B", null, null, false, null);
            Check(on.EndsWith("B HAT=Fancy PRIVATE EXTRA\r\n"), "restore flags");
            string changedHat = ChefPreferenceDocument.Edit(on, "B", null, "None", false, null);
            string updated = ChefPreferenceDocument.Edit(changedHat, null, null, null, false, true);
            Check(updated.Contains("B HAT=None PRIVATE EXTRA") && ChefPreferenceDocument.Parse(updated).LobbySwitch, "hat and lobby");
            string snapshot = file.ReadForEdit();
            File.WriteAllText(path, start);
            Check(!file.SaveEdit(snapshot, updated) && file.ReadForEdit() == start, "reject stale edit");
            File.Delete(path);
            File.WriteAllText(legacy, start, new System.Text.UTF8Encoding(true));
            Check(file.SaveEdit(start, updated) && !File.Exists(path) && File.ReadAllBytes(legacy)[0] == 0xef, "legacy path and BOM");
            Check(file.TryRead(65, out document) && document.LobbySwitch, "immediate refresh");
        }
        finally
        {
            File.Delete(path); File.Delete(legacy); Directory.Delete(directory);
        }
        Console.WriteLine("PASS: " + checks + " preference parsing, polling, precedence and retry checks; no game process used.");
    }
}
