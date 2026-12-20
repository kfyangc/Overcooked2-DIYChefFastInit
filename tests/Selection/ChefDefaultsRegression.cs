using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using OC2DIYChef;
using Team17.Online;

// Execute the production default resolution and initial-selection dispatch without Unity.
static class ChefDefaultsRegression
{
    static int assertions;
    static readonly ChefAvatarData first = new ChefAvatarData { HeadName = "Chef_First" };
    static readonly ChefAvatarData snowman = new ChefAvatarData { HeadName = "Chef_Snowman" };
    static readonly ChefAvatarData locked = new ChefAvatarData { HeadName = "Chef_Locked" };
    static readonly ChefAvatarData later = new ChefAvatarData { HeadName = "Chef_Later" };
    static readonly DIYChefAvatarData custom = new DIYChefAvatarData { HeadName = "Chef_Custom", LocalID = 23 };
    static readonly DIYChefAvatarData custom2 = new DIYChefAvatarData { HeadName = "Chef_Custom2", LocalID = 348 };

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        assertions++;
    }

    static void Configure(bool hasPreferences, params string[] names)
    {
        DIYChefCustomisation.preferredChefs = names.Select(x => new KeyValuePair<string, string>(x, "")).ToArray();
        DIYChefCustomisation.diyChefs = new List<DIYChefAvatarData> { custom, custom2 };
        DIYChefCustomisation.Warnings.Clear();
        ClientMessenger.Sent.Clear();
        PlayerHatNetwork.Sent.Clear();
        DIYChefCustomisation.userDIYChefID = new int[] { -1, -1, -1, -1 };
        var progress = new MetaGameProgress {
            AvatarDirectory = new AvatarDirectoryData { Avatars = new[] { first, snowman, locked, later } },
            Unlocked = new[] { first, snowman, later }
        };
        DIYChefCustomisation.ConfigureChefDefaults(progress, hasPreferences);
    }

    static void CheckInitial(uint avatar, int diy)
    {
        var user = new User { IsLocal = true, SelectedChefAvatar = 127 };
        ClientUserSystem.m_Users = new UserList(user);
        DIYChefCustomisation.ApplyDefaultChefSelection();
        Check(ClientMessenger.Sent.Count == 1 && ClientMessenger.Sent[0].Avatar == avatar,
            "initial ordinary avatar ID");
        Check(DIYChefCustomisation.userDIYChefID[0] == diy && PlayerHatNetwork.Sent.Count == 1, "initial custom ID stored and synchronized");
        Check(ClientMessenger.Sent[0].DIYAtDispatch == diy, "custom ID installed before ordinary dispatch");
        Check(PlayerHatNetwork.Sent[0] == user, "custom ID sent for the correct user");
    }

    static void InstalledCatalog()
    {
        string root = Path.Combine(Path.GetTempPath(), "chef-catalog-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var registered = new List<DIYChefAvatarData>();
            var warnings = new List<string>();
            string[] names = Enumerable.Range(0, 300).Select(i => "DIY" + i)
                .Concat(new[] { "Cat", "Chef_Cat", "Chef_First", "HATS" }).ToArray();
            foreach (var name in names)
            {
                string path = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
                File.WriteAllText(Path.Combine(path, "INFO"), name == "DIY2" ? "BODY=Chef_Fox" : "ID=42");
                File.WriteAllText(Path.Combine(path, "t_Head.png"), "");
                File.WriteAllText(Path.Combine(path, "m_Head.txt"), "");
            }
            Func<ChefCatalog> scan = () => new ChefCatalog(root, new[] { first.HeadName }, registered,
                (key, head) => new DIYChefAvatarData { DirectoryKey = key, HeadName = head,
                    LegacyID = ChefIdentity.LegacyID(File.ReadAllLines(Path.Combine(root, key, "INFO"))) }, warnings.Add);
            var catalog = scan();
            Check(registered.Count == 303 && registered.All(x => registered[x.LocalID] == x) &&
                catalog.Installed["DIY2"].LegacyID == null && catalog.Installed["DIY3"].LegacyID == 42,
                "installed catalog accepts repeated and omitted metadata without hats");
            var entries = catalog.Resolve(ChefPreferenceDocument.Parse("Cat\nChef_Cat\nDIY2\nChef_First\n").Chefs,
                hat => true, warnings.Add);
            Check(entries.Length == 3 && entries[0].Key != entries[1].Key && warnings.Count == 1,
                "distinct directory keys keep unique render names and report ambiguous official aliases");
            Check(!entries.Any(x => x.Key == catalog.Installed["DIY3"].HeadName), "disabled stays out of choices");
            Check(scan().Installed["DIY2"] == catalog.Installed["DIY2"] && registered.Count == 303,
                "rescan reuses registered instances");
        }
        finally { Directory.Delete(root, true); }
    }

    static void RandomSelection()
    {
        // Verify RandomChefPicker avoids repeating current chef and avoids local duplicates.
        Check(RandomChefPicker.PickIndex(0, -1, null, n => 0) == -1 &&
            RandomChefPicker.PickIndex(1, 0, null, n => 0) == 0,
            "RandomChefPicker handles empty and singleton pools cleanly");
        for (int curr = 0; curr < 5; curr++)
            for (int r = 0; r < 10; r++)
            {
                int pick = RandomChefPicker.PickIndex(5, curr, null, n => r % n);
                Check(pick >= 0 && pick < 5 && pick != curr,
                    "RandomChefPicker never repeats the current chef when >= 2 chefs are available");
            }
        var taken = new HashSet<int> { 0, 2, 4 };
        Check(RandomChefPicker.PickIndex(5, 1, taken, n => 0) == 3,
            "RandomChefPicker avoids both current chef and other local players' chefs when possible");
        var allOthers = new HashSet<int> { 0, 1, 2 };
        Check(RandomChefPicker.PickIndex(3, 1, allOthers, n => 0) != 1,
            "RandomChefPicker falls back cleanly to non-current chef if all entries are taken");
        Check(RandomChefPicker.PickIndex(4, 0, null, n => -7) >= 1,
            "RandomChefPicker safely clamps negative RNG values");
    }

    public static void Main()
    {
        RandomSelection();
        InstalledCatalog();
        Configure(true, first.HeadName, custom.HeadName, later.HeadName);
        Check(DIYChefCustomisation.defaultChefID == 0, "official first remains both initial and fallback");
        Check(DIYChefCustomisation.Warnings.Count == 0, "valid official default has no warning");
        CheckInitial(0, -1);

        Configure(true, custom.HeadName, later.HeadName, first.HeadName);
        Check(DIYChefCustomisation.defaultChefID == 3, "fallback follows preference order, not avatar directory order");
        Check(DIYChefCustomisation.Warnings.Count == 0, "custom first is valid when an official fallback follows");
        Check(DIYChefCustomisation.preferredChefs[0].Key == custom.HeadName,
            "custom chef remains first");
        CheckInitial(3, custom.LocalID);

        Configure(true, custom.HeadName, custom2.HeadName);
        Check(DIYChefCustomisation.defaultChefID == 1, "custom-only list falls back to snowman by name");
        Check(DIYChefCustomisation.Warnings.SequenceEqual(new[] { "默认厨师不可用" }),
            "missing official fallback produces the requested warning once");
        Localization.Language = SupportedLanguages.Japanese;
        Configure(true, custom.HeadName, custom2.HeadName);
        Check(DIYChefCustomisation.Warnings.SequenceEqual(new[] { "デフォルトシェフが無効です" }),
            "missing official fallback warning tracks current game language");
        Localization.Language = SupportedLanguages.Chinese;
        Check(DIYChefCustomisation.preferredChefs.Length == 2 &&
            DIYChefCustomisation.preferredChefs[1].Key == custom2.HeadName,
            "snowman is not inserted into a valid custom-only selection list");
        CheckInitial(1, custom.LocalID);

        Configure(true, locked.HeadName, custom2.HeadName, later.HeadName, first.HeadName);
        Check(DIYChefCustomisation.defaultChefID == 3, "locked official fallback is skipped");
        Check(DIYChefCustomisation.Warnings.Count == 0, "later unlocked fallback prevents a warning");
        CheckInitial(3, custom2.LocalID);

        Configure(true, locked.HeadName);
        Check(DIYChefCustomisation.Warnings.Count == 1 && DIYChefCustomisation.defaultChefID == 1,
            "no unlocked official fallback uses snowman and warns");
        Check(DIYChefCustomisation.preferredChefs.Last().Key == snowman.HeadName,
            "an otherwise unselectable list gets a usable switching entry");
        CheckInitial(1, -1);

        // Invalid resource entries have already been removed by registration.
        Configure(true);
        Check(DIYChefCustomisation.Enabled && DIYChefCustomisation.preferredChefs.Length == 1 &&
            DIYChefCustomisation.preferredChefs[0].Key == snowman.HeadName,
            "a configured list whose resources all failed remains usable with snowman");
        CheckInitial(1, -1);

        Configure(true, custom2.HeadName, first.HeadName);
        var local = new User { IsLocal = true, SelectedChefAvatar = 127 };
        var remote = new User { IsLocal = false, SelectedChefAvatar = 127 };
        var existing = new User { IsLocal = true, SelectedChefAvatar = 3 };
        var guest = new User { IsLocal = true, SelectedChefAvatar = 127 };
        ClientUserSystem.m_Users = new UserList(local, remote, existing, guest);
        DIYChefCustomisation.userDIYChefID = new int[] { -1, 91, 23, -1 };
        DIYChefCustomisation.ApplyDefaultChefSelection();
        Check(ClientMessenger.Sent.Count == 2 && PlayerHatNetwork.Sent.Count == 2,
            "both unselected local users receive defaults");
        Check(DIYChefCustomisation.userDIYChefID.SequenceEqual(new int[] { 348, 91, 23, 348 }),
            "remote and already selected local choices remain intact");
        Check(PlayerHatNetwork.Sent[0] == local && PlayerHatNetwork.Sent[1] == guest,
            "split guest receives its own synchronization");
        DIYChefCustomisation.ApplyDefaultChefSelection();
        Check(ClientMessenger.Sent.Count == 2, "repeated selection does not overwrite selected users");

        // Simulate a new local user after existing users have selected other appearances.
        var newcomer = new User { IsLocal = true, SelectedChefAvatar = 127 };
        ClientUserSystem.m_Users = new UserList(existing, remote, newcomer);
        DIYChefCustomisation.userDIYChefID = new int[] { 23, 91, -1, -1 };
        DIYChefCustomisation.ApplyDefaultChefSelection();
        Check(ClientMessenger.Sent.Count == 3 && PlayerHatNetwork.Sent.Last() == newcomer,
            "new local user receives the custom default");
        Check(DIYChefCustomisation.userDIYChefID.SequenceEqual(new int[] { 23, 91, 348, -1 }),
            "new-user defaults preserve existing choices");

        // Reconfiguring to an official default must clear any previous custom ID.
        Configure(true, first.HeadName);
        DIYChefCustomisation.userDIYChefID[0] = 348;
        CheckInitial(0, -1);
        DIYChefCustomisation.VerifyRollback();
        Configure(false);
        Check(!DIYChefCustomisation.Enabled && DIYChefCustomisation.defaultChefID == 127,
            "missing or empty preferences disable custom defaults");
        ClientUserSystem.m_Users = new UserList(new User { IsLocal = true, SelectedChefAvatar = 127 });
        DIYChefCustomisation.ApplyDefaultChefSelection();
        Check(ClientMessenger.Sent.Count == 0 && PlayerHatNetwork.Sent.Count == 0 &&
            DIYChefCustomisation.Warnings.Count == 0, "disabled defaults neither send messages nor warn");

        Console.WriteLine("PASS: " + assertions + " default-chef assertions; no Unity/game process used.");
    }
}

namespace HarmonyLib
{
    static class AccessTools
    {
        internal static MethodInfo Method(string name)
        {
            if (name != "ClientMessenger:ChefAvatar") throw new Exception("Unexpected method " + name);
            return typeof(ClientMessenger).GetMethod("ChefAvatar");
        }
    }
}

namespace Team17.Online
{
    public sealed class User
    {
        public bool IsLocal;
        public uint SelectedChefAvatar;
    }
    public sealed class UserList
    {
        public User[] _items;
        public int Count { get { return _items.Length; } }
        public UserList(params User[] users) { _items = users; }
    }
    static class ClientUserSystem
    {
        internal static UserList m_Users;
    }
}

public class ChefAvatarData { public string HeadName; }
public sealed class AvatarDirectoryData { public ChefAvatarData[] Avatars; }
public sealed class MetaGameProgress
{
    public AvatarDirectoryData AvatarDirectory;
    public ChefAvatarData[] Unlocked;
    public ChefAvatarData[] GetUnlockedAvatars() { return Unlocked; }
}

static class ClientMessenger
{
    internal sealed class Selection { public uint Avatar; public int DIYAtDispatch; }
    internal static readonly List<Selection> Sent = new List<Selection>();
    public static void ChefAvatar(uint avatar, User user)
    {
        int index = Array.IndexOf(ClientUserSystem.m_Users._items, user);
        Sent.Add(new Selection { Avatar = avatar, DIYAtDispatch = DIYChefCustomisation.userDIYChefID[index] });
        // Model the ordinary server response so already selected users are skipped next time.
        user.SelectedChefAvatar = avatar;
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
    public static SupportedLanguages Language = SupportedLanguages.Chinese;
    public static SupportedLanguages GetLanguage() { return Language; }
}

namespace OC2DIYChef
{
    public sealed class DIYChefAvatarData : ChefAvatarData { public int LocalID; public string DirectoryKey; public byte? LegacyID; }
    public static partial class DIYChefCustomisation
    {
        public static KeyValuePair<string, string>[] preferredChefs;
        public static uint defaultChefID = 127;
        public static List<DIYChefAvatarData> diyChefs;
        public static int[] userDIYChefID;
        public static bool Enabled { get { return defaultChefID != 127; } }
        internal static readonly List<string> Warnings = new List<string>();
        static void ShowWarningDialog(string text) { Warnings.Add(text); }
    }
    internal static class PlayerHatNetwork
    {
        internal static void Refresh() { }
        internal static readonly List<User> Sent = new List<User>();
        internal static void Send(User user) { Sent.Add(user); }
    }
}

namespace UnityEngine
{
    static class Time { internal const float realtimeSinceStartup = 0; }
    static class Object { internal static void Destroy(object value) { } }
}

namespace OC2DIYChef
{
    static class ResourceCache { internal static List<object> All = new List<object>(); }
    static class GameUtils { internal static MetaGameProgress GetMetaGameProgress() { return new MetaGameProgress(); } }
    static class DIYChefPlugin
    {
        internal static void Log(string message) { }
        internal static void Warn(string message) { }
    }
    public static partial class DIYChefCustomisation
    {
        static bool registered = true, enableLobbySwitchChef;
        static void IndexInstalled() { }
        static ChefCatalog Catalog { get; set; }
        static readonly List<object> diyHats = new List<object>();
        static System.Collections.IEnumerator LoadAllDIYHat(bool refresh)
        {
            diyHats.Add(new object());
            yield break;
        }
        static void LoadAllDIYChef(MetaGameProgress progress)
        {
            diyChefs.Add(new DIYChefAvatarData());
            ResourceCache.All.Add(new object());
            defaultChefHead = "invalid";
            throw new IOException("simulate interrupted catalog refresh");
        }

        internal static void VerifyRollback()
        {
            string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            preferenceFile = new ChefPreferenceFile(root);
            int before = diyChefs.Count;
            var choices = preferredChefs;
            string fallback = defaultChefHead;
            UpdatePreferences();
            ChefPreferenceDocument retry;
            if (diyChefs.Count != before || diyHats.Count != 0 || ResourceCache.All.Count != 0 ||
                choices != preferredChefs || defaultChefHead != fallback || PreferenceRevision != 0 ||
                !preferenceFile.TryRead(5, out retry)) throw new Exception("incomplete refresh rollback");
        }
    }
}
