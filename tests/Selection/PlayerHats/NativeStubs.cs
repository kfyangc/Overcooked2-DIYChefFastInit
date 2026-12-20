using System;
using System.Collections.Generic;

namespace BepInEx.Configuration
{
    public class AcceptableValueBase { }
    public sealed class ConfigDescription
    {
        public string Description;
        public AcceptableValueBase AcceptableValues;
        public object[] Tags;
        public ConfigDescription(string description, AcceptableValueBase acceptableValues = null, params object[] tags)
        {
            Description = description;
            AcceptableValues = acceptableValues;
            Tags = tags;
        }
    }
    public sealed class ConfigEntry<T> { public T Value; public ConfigDescription Description; }
    public sealed class ConfigFile
    {
        readonly Dictionary<string, object> values = new Dictionary<string, object>();
        public ConfigEntry<T> Bind<T>(string section, string key, T value, string description)
        {
            return Bind(section, key, value, new ConfigDescription(description));
        }
        public ConfigEntry<T> Bind<T>(string section, string key, T value, ConfigDescription description)
        {
            string identity = section + "/" + key;
            if (!values.ContainsKey(identity)) values[identity] = new ConfigEntry<T> { Value = value, Description = description };
            return (ConfigEntry<T>)values[identity];
        }
    }
}
namespace UnityEngine
{
    public class Component
    {
        public GameObject gameObject;
        public T GetComponent<T>() where T : Component { return gameObject.GetComponent<T>(); }
    }
    public class MonoBehaviour : Component { }
    public sealed class GameObject
    {
        readonly List<Component> components = new List<Component>();
        public bool activeInHierarchy = true;
        public T GetComponent<T>() where T : Component
        { foreach (var part in components) if (part is T) return (T)part; return null; }
        public T AddComponent<T>() where T : Component, new()
        { var part = new T { gameObject = this }; components.Add(part); return part; }
    }
}
public class ChefAvatarData { public string HeadName = "Chef_Fox"; }
public static class GameSession { public sealed class SelectedChefData { public ChefAvatarData Character = new ChefAvatarData(); } }
public sealed class ChefMeshReplacer : UnityEngine.MonoBehaviour
{
    public enum ChefModelType { FrontEnd }
    public UnityEngine.GameObject ChefModel = new UnityEngine.GameObject();
    public GameSession.SelectedChefData Data = new GameSession.SelectedChefData();
    public GameSession.SelectedChefData GetChefData() { return Data; }
}
public sealed class HatMeshVisibility : UnityEngine.MonoBehaviour
{
    public enum VisState { None, Fancy, Festive, Baseball }
    public VisState m_initialVisState = VisState.Festive;
    public int Setups;
    public void Setup(VisState state) { Setups++; }
}
public sealed class FrontendChef : UnityEngine.MonoBehaviour
{
    public HatMeshVisibility.VisState m_HatState;
    public void SetChefHat(HatMeshVisibility.VisState state) { OC2DIYChef.HatData.SetChefHat(gameObject, ref state); }
}
namespace Team17.Online
{
    public enum EngagementSlot { One, Two, Three, Four }
    public sealed class User
    {
        public enum MachineID { One = 1, Two, Three, Four }
        public enum SplitStatus { Whole, SplitPadMain, SplitPadGuest }
        public Platform PlatformID;
        public uint SelectedChefAvatar = 1;
        public bool IsLocal;
        public MachineID Machine;
        public EngagementSlot Engagement;
        public SplitStatus Split;
        public GameSession.SelectedChefData SelectedChefData;
    }
    public sealed class UserList
    {
        public User[] _items = new User[0];
        public int Count { get { return _items.Length; } }
        public int FindIndex(Func<User, bool> match)
        { for (int i = 0; i < _items.Length; i++) if (match(_items[i])) return i; return -1; }
    }
    public static class ClientUserSystem { public static UserList m_Users = new UserList(); public static Action usersChanged; }
}
namespace Team17.Online.Multiplayer.Messaging
{
    public enum MessageType { }
}
namespace OC2DIYChef
{
    public sealed class ResourceCache
    {
        internal AppearanceSource Source;
        public bool Failed(ChefMeshReplacer.ChefModelType type) { return false; }
    }
    public sealed class HatData
    {
        public bool Downloaded;
        public string HatName;
        public string sourceName = "";
        public UnityEngine.GameObject prefab;
        public ResourceCache Resources = new ResourceCache();
        public static int Applied;
        public static string Last;
        public static void SetChefHat(UnityEngine.GameObject actor, ref HatMeshVisibility.VisState state)
        { Applied++; Last = PlayerHats.Resolve(actor, actor.GetComponent<ChefMeshReplacer>().Data.Character.HeadName); }
    }
    static class ChefLoading { public static int Requests; public static void RequestHat(HatData hat) { Requests++; } }
    public sealed class DIYChefAvatarData
    {
        public ResourceCache Resources = new ResourceCache();
        public int LocalID = -1;
        public string HeadName = "";
        public string DirectoryKey = "";
    }
    public static class DIYChefCustomisation
    {
        public static KeyValuePair<string, string>[] preferredChefs = { new KeyValuePair<string, string>("Chef_Fox", "Fancy") };
        public static readonly List<HatData> diyHats = new List<HatData>();
        public static readonly List<DIYChefAvatarData> diyChefs = new List<DIYChefAvatarData>();
        public static int[] userDIYChefID = { -1, -1, -1, -1 };
        public static string defaultChefHead = "";
        internal static ChefCatalog Catalog = new ChefCatalog();
        internal static SourceIndex Index = new SourceIndex();
        internal static HashSet<string> PrivateChefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal static HashSet<string> PrivateHats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal static bool IsChefPrivate(string key) { return !string.IsNullOrEmpty(key) && PrivateChefs.Contains(key); }
        internal static bool IsHatPrivate(string name) { return !string.IsNullOrEmpty(name) && PrivateHats.Contains(name); }
    }
}
