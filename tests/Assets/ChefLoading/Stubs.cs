using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using OC2DIYChef;
using UnityEngine;

namespace HarmonyLib
{
    static class AccessTools
    {
        public static FieldInfo Field(Type type, string name) { return type.GetField(name); }
    }
}

namespace UnityEngine
{
    public class GameObject
    {
        readonly Dictionary<Type, MonoBehaviour> components = new Dictionary<Type, MonoBehaviour>();
        public T AddComponent<T>() where T : MonoBehaviour, new()
        {
            var component = new T { gameObject = this };
            components.Add(typeof(T), component);
            return component;
        }
        public T GetComponent<T>() where T : MonoBehaviour
        {
            MonoBehaviour c;
            return components.TryGetValue(typeof(T), out c) ? (T)c : null;
        }
        public T[] GetComponentsInChildren<T>(bool inactive) { return new T[0]; }
    }
    public class MonoBehaviour
    {
        public GameObject gameObject;
        public bool isActiveAndEnabled = true;
        public T GetComponent<T>() where T : MonoBehaviour { return gameObject.GetComponent<T>(); }
        public int GetInstanceID() { return GetHashCode(); }
    }
    public class Renderer : MonoBehaviour { }
    public class Camera { public static Camera current; public static Action<Camera> onPostRender; }
    static class Time { public const int frameCount = 0; public const float unscaledDeltaTime = 0; public static float realtimeSinceStartup; }
    enum TextureFormat { DXT1, DXT5 }
    static class SystemInfo { public static bool SupportsTextureFormat(TextureFormat format) { return true; } }
}

class ChefAvatarData { public string HeadName = "Official"; }
class GameSession
{
    public class SelectedChefData
    {
        public ChefAvatarData Character;
        public object Colour;
        public SelectedChefData(ChefAvatarData chef, object colour) { Character = chef; Colour = colour; }
    }
}
class ChefMeshReplacer : MonoBehaviour
{
    public enum ChefModelType { FrontEnd, UI, InGame }
    public ChefModelType m_modelType = ChefModelType.FrontEnd;
    public GameObject ChefModel;
    public GameSession.SelectedChefData Data;
    public GameSession.SelectedChefData GetChefData() { return Data; }
}
class FrontendChef : MonoBehaviour
{
    public HatMeshVisibility.VisState m_HatState = HatMeshVisibility.VisState.Fancy;
    public GameObject ChefModel { get { return GetComponent<ChefMeshReplacer>().ChefModel; } }
    public readonly List<string> Applied = new List<string>();
    public void SetChefHat(HatMeshVisibility.VisState hat) { m_HatState = hat; }

    // Replay the two nested Harmony prefixes in the order the native setters call them.
    public void SetChefData(GameSession.SelectedChefData data, bool force)
    {
        if (!ChefLoading.Applying && !ChefLoading.Submit(this, data, force)) return;
        var replacer = GetComponent<ChefMeshReplacer>();
        ChefLoading.EnsureImmediate(ref data, replacer);
        replacer.Data = data;
        replacer.ChefModel = new GameObject();
        Applied.Add(data.Character.HeadName);
        ChefLoading.Track(replacer, data);
    }
}
class UIPlayerMenuBehaviour : MonoBehaviour { }
class HatMeshVisibility { public enum VisState { Fancy } }

namespace OC2DIYChef
{
    class User { public bool IsLocal; }
    class PlayerHatOwner : MonoBehaviour { public User User; }
    class ChefGridPortraitActor : MonoBehaviour { }
    class LiveChefAppearance : MonoBehaviour { }
    class ResourceUse : MonoBehaviour
    {
        public void CaptureMaterials() { }
        public static void Attach(GameObject model, ResourceCache cache) { }
    }
    class DIYChefAvatarData : ChefAvatarData
    {
        public static bool AllowsPart(string name) { return true; }
        public ChefAvatarData template = new ChefAvatarData();
        public ResourceCache Resources = new ResourceCache();
        public GameObject GetPrefab(ChefMeshReplacer.ChefModelType type) { return Resources.Model; }
    }
    class HatData { public string HatName = ""; public GameObject prefab = null; public ResourceCache Resources = new ResourceCache(); }
    static class PlayerHats { public static string Resolve(GameObject actor, string name) { return ""; } }
    static class DIYChefCustomisation { public static List<HatData> diyHats = new List<HatData>(); public static void Shutdown() { } }
    class ResourceCache
    {
        internal readonly List<MeshBinding> Bindings = new List<MeshBinding>();
        internal Mesh Own(Mesh mesh, long bytes) { Bytes += (int)bytes; return mesh; }
        public AppearanceSource Source = new AppearanceSource();
        public static List<ResourceCache> All = new List<ResourceCache>();
        public static ResourceCache Worker = null;
        public ResourceCache Data = null;
        public bool Completed = true, ImportFailed, Imported = false, IsHat = false;
        public string Name = "test", Path = "";
        public int LastUsed = 0, References = 0, Bytes = 0;
        public HatData Hat = null;
        public HashSet<ChefMeshReplacer.ChefModelType> FailedModels = new HashSet<ChefMeshReplacer.ChefModelType>();
        public GameObject Model;
        public int Starts;
        public bool Fail, Pause;
        public bool Ready(ChefMeshReplacer.ChefModelType type) { return Model != null; }
        public bool Failed(ChefMeshReplacer.ChefModelType type) { return ImportFailed || FailedModels.Contains(type); }
        public IEnumerator Prepare(ChefMeshReplacer.ChefModelType type, bool preparedOnly = false)
        {
            Starts++;
            if (Pause)
            {
                Worker = this;
                Completed = false;
                yield return null;
                Worker = null;
            }
            yield return null;
            if (Fail) throw new FormatException("fixture");
            Model = new GameObject();
        }
        public void Evict() { Model = null; Bytes = 0; }
    }
    class AppearanceSource { public string Hash, PackageHash, Error; }
    class ImportWorker
    {
        public static ImportWorker Last;
        public bool Completed, Cancelled;
        public Exception Error;
        public Func<Func<bool>, object> ReadPackage;
        public ImportWorker(string path, bool hat, Predicate<string> parts) { }
        public void Start(bool backgroundCache) { if (!backgroundCache) throw new Exception(); Last = this; }
        public void Cancel() { Cancelled = true; }
        public void Finish()
        {
            try { if (!Cancelled) ReadPackage(() => Cancelled); }
            catch (Exception e) { Error = e; }
            Completed = true;
        }
    }
    static class PackageStore
    {
        public static bool Enabled = true;
        public static object Load(AppearanceSource source, Func<bool> cancel, bool validateOnly)
        {
            if (!validateOnly || cancel()) throw new Exception();
            source.PackageHash = "prepared";
            return null;
        }
    }
    static class DIYChefPlugin { public static void Log(string message) { } public static void Warn(string message) { } }
    static class ConfigSettings { public const object HiddenTag = null; }
    static class AppearanceTexture { public static bool Dxt1, Dxt5; }
    static class AppearanceCodec { public static void Initialise(string path) { } }
    static class AssetDiskCache
    {
        public static bool Enabled;
        public static string Root;
        public static Action<string> Log;
        public const int PendingWriteBytes = 0;
        public static void StartTextureCompression() { }
        public static void StopTextureCompression() { }
    }
    class AssetHash : IDisposable
    {
        public static Action<string> Warning;
        public bool IsNative { get { return true; } }
        public static AssetHash Create() { return new AssetHash(); }
        public void Dispose() { }
    }
    static class Lz4Codec { public static bool Initialise(string path, Action<string> log) { return true; } }
    static class TextureUpgrade { public static void Update(ResourceCache active, bool allowStart = true) { } public static void Shutdown() { } }
    static class ChefSelectionMenu { public static void Clear() { } }
    static class ProcessMemory
    {
        public static int Available = 800;
        public static int AvailableMiB(out string limiting) { limiting = "address"; return Available; }
        public static string Read() { return ""; }
    }
    static class ChefGridPortraitCache { public const int PendingWriteBytes = 0; }
    static class NativePixelBuffer { public const int AllocatedBytes = 0; }
}
namespace BepInEx { static class Paths { public const string CachePath = ""; } }
namespace BepInEx.Configuration
{
    class ConfigEntry<T> { public T Value { get; set; } }
    class ConfigDescription { public ConfigDescription(string text, object range, object tag) { } }
    class ConfigFile { public ConfigEntry<T> Bind<T>(string section, string key, T value, ConfigDescription help) { return new ConfigEntry<T>(); } }
}
