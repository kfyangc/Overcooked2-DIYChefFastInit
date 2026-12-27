using System;
using System.IO;
using System.Linq;
using System.Text;
using OC2DIYChef;

static partial class Regression
{
    sealed class Installation : IDisposable
    {
        public readonly string Root, Plugins, Old, Current;

        public Installation()
        {
            Root = Path.Combine(Path.GetTempPath(), "厨师 迁移-" + Guid.NewGuid().ToString("N"));
            Plugins = Path.Combine(Root, "BepInEx", "plugins");
            Old = Path.Combine(Plugins, "OC2DIYChef");
            Current = Path.Combine(Plugins, "OC2DIYChef-FastInit");
            Directory.CreateDirectory(Current);
            Put(Current, "prefer.example.txt", "Chef_Snowman");
        }

        public LegacyChefMigration Find()
        {
            return Candidates().SingleOrDefault();
        }

        public LegacyChefMigration[] Candidates()
        {
            return LegacyChefMigration.FindAll(Plugins, Current, path => File.ReadAllText(path) == "1.3");
        }

        public void Dispose() { Directory.Delete(Root, true); }
    }

    static string Put(string root, string path, string text)
    {
        string full = Path.Combine(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, text, new UTF8Encoding(true));
        return full;
    }

    static void Check(bool result, string message)
    {
        if (!result) throw new Exception(message);
    }

    static void ImportOldList()
    {
        using (var game = new Installation())
        {
            Check(game.Find() == null, "fresh install should not prompt");
            string source = Put(game.Old, "prefer.txt.txt", "# 旧列表\r\nChef_Buck HAT=Festive\r\nLOBBYSWITCHCHEF=TRUE\r\n");
            var original = File.ReadAllBytes(source);
            var migration = game.Find();
            Check(migration != null && !File.Exists(Path.Combine(game.Current, "prefer.txt")), "discovery is read-only");
            string backup = migration.Import();
            Check(File.ReadAllBytes(Path.Combine(game.Current, "prefer.txt")).SequenceEqual(original),
                "restore double-extension list under canonical name with original BOM and CRLF");
            Check(Path.GetDirectoryName(backup) == Path.Combine(game.Root, "BepInEx", "plugin-backups") &&
                File.ReadAllBytes(Path.Combine(backup, "prefer.txt.txt")).SequenceEqual(original),
                "the original list remains outside plugin discovery");
            Check(!Directory.Exists(game.Old) && game.Find() == null, "no repeated migration");
        }
    }

    static void RespectCurrentPreferences()
    {
        foreach (string name in new[] { "prefer.txt", "prefer.txt.txt" })
        {
            using (var game = new Installation())
            {
                var old = Put(game.Old, "prefer.txt", "Chef_Buck\n");
                var pending = game.Find();
                string current = Put(game.Current, name, "Chef_Fox\n");
                Check(game.Find() == null, "a single configured chef suppresses the entire migration");
                Check(pending.Import() == null && File.Exists(old) && File.ReadAllText(current) == "Chef_Fox\n",
                    "saving during the prompt wins");
                Put(game.Current, name, "Chef_Fox");
                Put(game.Current, name == "prefer.txt" ? "prefer.txt.txt" : "prefer.txt", "");
                Check(game.Find() == null, "one nonempty list always protects both filenames");
            }
            using (var game = new Installation())
            {
                Put(game.Old, "prefer.txt", "Chef_Buck HAT=Fancy\n");
                const string settings = "# keep me\n// notes\n# DIYChef-OFF Chef_Fox\nLOBBYSWITCHCHEF=TRUE\nPRIVATE_HAT=Star";
                string file = Put(game.Current, name, settings);
                string backup = game.Find().Import();
                string text = new ChefPreferenceFile(game.Current).ReadForEdit();
                var result = ChefPreferenceDocument.Parse(text);
                Check(result.Chefs.Length == 1 && result.Chefs[0].Key == "Chef_Buck" &&
                    result.LobbySwitch && result.PrivateHats.Contains("Star") && text.Contains(settings),
                    "a file with directives, comments and disabled rows still permits importing the old list");
                Check(File.ReadAllText(name == "prefer.txt" ? backup + ".prefer.txt" : file) == settings,
                    "existing preferences without chefs survive in their original form");
            }
            foreach (string blank in new string[] { null, "", " \t\r\n" })
            {
                using (var game = new Installation())
                {
                    Put(game.Old, "prefer.txt", "Chef_Buck\n");
                    Put(game.Old, "prefer.txt.txt", "Chef_Fox");
                    if (blank == null) File.WriteAllBytes(Path.Combine(game.Current, name), new byte[0]);
                    else Put(game.Current, name, blank);
                    var migration = game.Find();
                    Check(migration != null && migration.Import() != null &&
                        new ChefPreferenceFile(game.Current).ReadForEdit() == "Chef_Buck\n",
                        "zero bytes, BOM-only and whitespace permit migration and normal filename wins");
                }
            }
        }
    }

    static void SeparateLegacyInstallationOnly()
    {
        using (var game = new Installation())
        {
            Put(game.Old, "prefer.txt", "Chef_Buck");
            string oldDll = Put(game.Old, "OC2DIYChef.dll.disabled", "1.3");
            var migration = game.Find();
            Check(migration != null, "a disabled 1.x plugin can be imported");
            Check(LegacyChefMigration.FindAll(game.Plugins, game.Old, path => true).Length == 0 &&
                LegacyChefMigration.FindAll(game.Plugins, game.Plugins, path => true).Length == 0,
                "do not migrate an in-place upgrade or a shared plugins root");
            File.WriteAllText(oldDll, "2.0");
            Check(game.Find() == null && migration.Import() == null && File.Exists(oldDll),
                "a modern plugin is not a migration source, including after detection");
            File.WriteAllText(oldDll, "1.3");
            string peer = Put(game.Old, "OtherMod.dll", "another plugin");
            Check(game.Find() == null && File.Exists(peer), "never archive a shared plugin directory");
            File.Delete(peer);
            string nested = Put(game.Old, "Resources/Fox/hidden.dll", "unknown assembly");
            Check(game.Find() == null && File.Exists(nested), "never copy nested binaries into plugin discovery");
        }
    }

    static void ImportInstalledAssets()
    {
        foreach (bool hasList in new[] { true, false })
        {
            using (var game = new Installation())
            {
                if (hasList) Put(game.Old, "prefer.txt", "Chef_Fox\n熊 HAT=Star");
                Put(game.Old, "OC2DIYChef.dll", "1.3");
                Put(game.Old, "official-all.txt", "old defaults");
                Put(game.Old, "Resources/bindposes.dat", "old skeleton");
                Put(game.Old, "Resources/熊/INFO", "ID=28");
                Put(game.Old, "Resources/熊/source/credits.txt", "author");
                Put(game.Old, "Resources/Other/Head.obj", "not enabled");
                Put(game.Old, "Resources/HATS/Star/Star.obj", "hat");
                Put(game.Current, "Resources/Current/Head.obj", "untouched");
                var watcher = new ChefPreferenceFile(game.Current);
                ChefPreferenceDocument snapshot;
                Check(watcher.TryRead(12, out snapshot), "initial catalog before migration");
                var migration = game.Find();
                Check(migration != null, "an installed collection without a list is still useful");
                string backup = migration.Import();
                watcher.RefreshNow();
                Check(watcher.TryRead(12, out snapshot) && snapshot.Chefs.Length == (hasList ? 2 : 0),
                    "a completed migration forces a catalog refresh even for only models and no list");
                Check(File.ReadAllText(Path.Combine(game.Current, "Resources/熊/INFO")) == "ID=28" &&
                    File.ReadAllText(Path.Combine(game.Current, "Resources/熊/source/credits.txt")) == "author" &&
                    File.ReadAllText(Path.Combine(game.Current, "Resources/Other/Head.obj")) == "not enabled" &&
                    File.ReadAllText(Path.Combine(game.Current, "Resources/HATS/Star/Star.obj")) == "hat" &&
                    File.ReadAllText(Path.Combine(game.Current, "Resources/Current/Head.obj")) == "untouched",
                    "install every chef and hat, including inactive and nested files");
                Check(File.Exists(Path.Combine(backup, "OC2DIYChef.dll")) &&
                    File.Exists(Path.Combine(backup, "Resources/熊/INFO")) && !Directory.Exists(game.Old) &&
                    !File.Exists(Path.Combine(game.Current, "Resources/bindposes.dat")) &&
                    !File.Exists(Path.Combine(game.Current, "official-all.txt")) &&
                    Directory.GetFiles(game.Plugins, "*.dll", SearchOption.AllDirectories).Length == 0,
                    "archive old plugin and originals, never install a second plugin");
                Check(game.Find() == null && File.Exists(Path.Combine(game.Current, "prefer.txt")) == hasList,
                    "do not manufacture a list or repeat a model-only migration");
            }
        }
    }

    static void PreserveBothVersionsWithoutDll()
    {
        using (var game = new Installation())
        {
            // Manager upgrades can leave the player's data with no DLL.
            const string original = "# Fox HAT=Star\r\nFox\tHAT=Star PRIVATE\r\nChef_Buck HAT=Star\r\n" +
                "PRIVATE_HAT=Star\r\n# DIYChef-OFF Fox2 HAT=Star\r\nFox_legacy\r\n";
            Put(game.Old, "prefer.txt", original);
            Put(game.Old, "Resources/Fox/INFO", "ID=5");
            Put(game.Old, "Resources/Fox/Head.obj", "old fox");
            Put(game.Old, "Resources/Fox_legacy/Head.obj", "second fox");
            Put(game.Old, "Resources/HATS/Star/Star.obj", "old hat");
            Put(game.Old, "Resources/HATS/Star/m_Star.txt", "material");
            Put(game.Old, "Resources/HATS/Star/t_Star.png", "texture");
            Put(game.Current, "Resources/Fox/INFO", "ID=5");
            Put(game.Current, "Resources/Fox/Head.obj", "new fox");
            Put(game.Current, "Resources/HATS/Star/Star.obj", "new hat");
            Put(game.Current, "Resources/HATS/Star_legacy/Star_legacy.obj", "another hat");
            foreach (string folder in new[] { game.Old, game.Current })
                Put(folder, "Resources/Same/Head.obj", "identical");
            string backup = game.Find().Import();
            string resources = Path.Combine(game.Current, "Resources");
            Check(File.ReadAllText(Path.Combine(resources, "Fox/Head.obj")) == "new fox" &&
                File.ReadAllText(Path.Combine(resources, "Fox_legacy2/Head.obj")) == "old fox" &&
                File.ReadAllText(Path.Combine(resources, "Fox_legacy/Head.obj")) == "second fox" &&
                Directory.GetDirectories(resources, "Same*").Length == 1, "deduplicate identical folders and preserve conflicting ones");
            string hat = Path.Combine(resources, "HATS/Star_legacy2");
            Check(File.ReadAllText(Path.Combine(hat, "Star_legacy2.obj")) == "old hat" &&
                File.ReadAllText(Path.Combine(hat, "m_Star_legacy2.txt")) == "material" &&
                File.ReadAllText(Path.Combine(hat, "t_Star_legacy2.png")) == "texture",
                "a renamed hat still satisfies the mesh, material and texture naming rules");
            string text = new ChefPreferenceFile(game.Current).ReadForEdit();
            Check(text == "# Fox HAT=Star\r\nFox_legacy2\tHAT=Star_legacy2 PRIVATE\r\nChef_Buck HAT=Star_legacy2\r\n" +
                "PRIVATE_HAT=Star_legacy2\r\n# DIYChef-OFF Fox2 HAT=Star_legacy2\r\nFox_legacy\r\n" &&
                File.ReadAllText(Path.Combine(backup, "prefer.txt")) == original,
                "only actual references change, including disabled rows and private hats");
        }
    }

    static void RecoverFailedPublish()
    {
        using (var game = new Installation())
        {
            string list = Put(game.Old, "prefer.txt", "Fox HAT=Star");
            Put(game.Old, "Resources/Fox/INFO", "ID=8");
            Put(game.Old, "Resources/HATS/Star/Star.obj", "source");
            string conflict = Path.Combine(game.Current, "prefer.txt");
            var pending = game.Find();
            // A directory blocks the final file rename after the new folders are published.
            Directory.CreateDirectory(conflict);
            bool failed = false;
            try { pending.Import(); }
            catch (IOException) { failed = true; }
            catch (UnauthorizedAccessException) { failed = true; }
            Check(failed && File.ReadAllText(list) == "Fox HAT=Star" &&
                File.Exists(Path.Combine(game.Old, "Resources/HATS/Star/Star.obj")) &&
                Directory.Exists(conflict) && !Directory.Exists(Path.Combine(game.Current, "Resources")),
                "publication failure restores both original trees");
            Directory.Delete(conflict);
            Check(game.Find().Import() != null && File.ReadAllText(conflict) == "Fox HAT=Star" &&
                Directory.GetDirectories(Path.Combine(game.Current, "Resources"), "Fox*").Length == 1,
                "a retry installs exactly one copy");
        }
    }

    static void RecognizeRenamedDirectories()
    {
        using (var game = new Installation())
        {
            Put(game.Plugins, "Unrelated/prefer.txt", "color=blue\n# Chef_Buck");
            Put(game.Plugins, "Unrelated/Resources/Tree/INFO", "notes");
            Put(game.Plugins, "Empty/prefer.txt", "# Chef_Buck\nLOBBYSWITCHCHEF=TRUE");
            Put(game.Plugins, "New/renamed.dll", "2.0");
            Put(game.Plugins, "New/prefer.txt", "Chef_Buck");
            Put(game.Current, "Resources/Fox/INFO", "ID=5");
            Put(game.Current, "Resources/Fox/Head.obj", "not an upgrade source");
            Put(game.Current, "Resources/Fox/prefer.txt", "Chef_Eagle");
            Check(game.Candidates().Length == 0, "exclude unrelated files, the current install and newer versions");
            Put(game.Plugins, "A/renamed.dll.disabled", "1.3");
            Put(game.Plugins, "A/prefer.txt", "custom-name");
            Put(game.Plugins, "B/旧厨师/prefer.txt.txt", "Chef_Buck\r\nChef_Gertie");
            Put(game.Plugins, "C/Resources/Bear/INFO", "ID=42");
            Put(game.Plugins, "C/Resources/Bear/Head.obj", "mesh");
            Put(game.Plugins, "D/Resources/HATS/Star/t_Star.png", "texture");
            Put(game.Plugins, "D/Resources/HATS/Star/m_Star.txt", "material");
            Put(game.Plugins, "D/Resources/HATS/Star/Star.obj", "mesh");
            Put(game.Plugins, "E/prefer.txt", "MyChef HAT=Fancy");
            var candidates = game.Candidates();
            Check(string.Join("|", candidates.Select(x => x.RelativePath)) == "A|B/旧厨师|C|D|E",
                "renamed installs are recognized by legacy metadata, explicit chef rows or model structure");
            string backup = candidates[1].Import();
            Check(Path.GetDirectoryName(backup) == Path.Combine(game.Root, "BepInEx", "plugin-backups") &&
                File.ReadAllText(Path.Combine(game.Current, "prefer.txt")) == "Chef_Buck\r\nChef_Gertie" &&
                File.Exists(Path.Combine(game.Plugins, "A/prefer.txt")) && Directory.Exists(Path.Combine(game.Plugins, "C")) &&
                game.Candidates().Length == 0, "only the selected directory migrates, all others are protected");
        }
    }

    static void LeaveUnselectedFilesInPlace()
    {
        using (var game = new Installation())
        {
            string other = Put(game.Old, "copy/prefer.txt", "Chef_Fox");
            string notes = Put(game.Old, "player-notes.txt", "separate data");
            Put(game.Old, "prefer.txt", "# no active rows");
            Put(game.Old, "prefer.txt.txt", "Chef_Buck");
            Put(game.Old, "Resources/Fox/INFO", "ID=7");
            var candidates = game.Candidates();
            Check(candidates.Length == 2 && candidates[0].RelativePath == "OC2DIYChef",
                "separate lists nested under one parent remain independently selectable");
            var backup = candidates[0].Import();
            Check(File.ReadAllText(other) == "Chef_Fox" && File.ReadAllText(notes) == "separate data" &&
                File.Exists(Path.Combine(backup, "Resources/Fox/INFO")) &&
                File.ReadAllText(Path.Combine(backup, "prefer.txt")) == "# no active rows" &&
                File.ReadAllText(Path.Combine(game.Current, "prefer.txt")) == "Chef_Buck",
                "archive only selected data and prefer the source list with active rows");
        }
    }

    static void MatchExistingHatSpelling()
    {
        using (var game = new Installation())
        {
            Put(game.Old, "prefer.txt", "Chef_Buck HAT=cap\nPRIVATE_HAT=Hat_Star\n");
            foreach (string name in new[] { "Cap", "cap" })
            {
                string root = name == "Cap" ? game.Current : game.Old;
                Put(root, "Resources/HATS/" + name + "/" + name + ".obj", "same");
                Put(root, "Resources/HATS/" + name + "/t_" + name + ".png", "same");
                Put(root, "Resources/HATS/" + name + "/m_" + name + ".txt", "same");
            }
            Put(game.Old, "Resources/HATS/Star/Star.obj", "older");
            Put(game.Current, "Resources/HATS/Star/Star.obj", "newer");
            Check(game.Find().Import() != null, "import shared hat");
            var doc = ChefPreferenceDocument.Parse(new ChefPreferenceFile(game.Current).ReadForEdit());
            Check(doc.Chefs[0].Value == "Cap" && doc.PrivateHats.Contains("Star_legacy") &&
                Directory.GetDirectories(Path.Combine(game.Current, "Resources/HATS")).Length == 3,
                "reuse the installed spelling for identical hats and retain private hat aliases after conflicts");
        }
    }

    static int Main()
    {
        try
        {
            ImportOldList();
            RespectCurrentPreferences();
            SeparateLegacyInstallationOnly();
            ImportInstalledAssets();
            PreserveBothVersionsWithoutDll();
            RecoverFailedPublish();
            RecognizeRenamedDirectories();
            LeaveUnselectedFilesInPlace();
            MatchExistingHatSpelling();
            DeclineOrCancel();
            ConfirmAndRefresh();
            InterruptedDialog();
            PickOneDirectory();
            Console.WriteLine("PASS: legacy chef migration in temporary plugin directories");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
