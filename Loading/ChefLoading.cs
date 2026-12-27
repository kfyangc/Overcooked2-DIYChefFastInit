using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Threading;
using UnityEngine;

namespace OC2DIYChef
{
    internal static class ChefLoading
    {
        sealed class Request
        {
            internal FrontendChef View;
            internal ChefMeshReplacer Replacer;
            internal GameSession.SelectedChefData Data;
            internal bool Force;
            internal ChefMeshReplacer.ChefModelType Type;
            internal Stopwatch Timer = Stopwatch.StartNew();
        }

        static readonly Dictionary<int, Request> pending = new Dictionary<int, Request>();
        // Speculative work shares the normal worker and frame budget.
        static readonly Dictionary<ResourceCache, ChefMeshReplacer.ChefModelType> warmups =
            new Dictionary<ResourceCache, ChefMeshReplacer.ChefModelType>();

        internal static void WarmGame(DIYChefAvatarData chef)
        {
            warmups[chef.Resources] = ChefMeshReplacer.ChefModelType.InGame;
        }

        internal static void WarmDefault(DIYChefAvatarData chef)
        {
            if (chef != null) warmups[chef.Resources] = ChefMeshReplacer.ChefModelType.FrontEnd;
        }

        static readonly HashSet<HatData> requestedHats = new HashSet<HatData>();
        internal static void RequestHat(HatData hat) { requestedHats.Add(hat); }
        static readonly FieldInfo modelType = AccessTools.Field(typeof(ChefMeshReplacer), "m_modelType");
        static readonly int CacheBudgetMiB = IntPtr.Size == 4 ? 64 : 128;
        static readonly int MaxCachedChefs = IntPtr.Size == 4 ? 3 : 6;
        static ConfigEntry<bool> diagnostics;
        static IEnumerator work;
        static ResourceCache active;
        static bool preparingUI;
        static ChefMeshReplacer.ChefModelType activeType;
        static long workTicks;
        static readonly List<float> frames = new List<float>();
        static float nextReport;
        internal static bool Applying;
        internal static bool Idle { get { return work == null && pending.Count == 0 && warmups.Count == 0 && requestedHats.Count == 0; } }
        internal static bool Diagnostics { get { return diagnostics != null && diagnostics.Value; } }

        internal static void Configure(ConfigFile config)
        {
            diagnostics = config.Bind("Loading", "Diagnostics", false,
                new ConfigDescription("Log frame P95/max, process memory and first camera-render latency.", null, ConfigSettings.HiddenTag));
            AssetDiskCache.Enabled = true;
            AssetDiskCache.Root = Path.Combine(Paths.CachePath, "DIYChefFastInit");
            AssetDiskCache.Log = DIYChefPlugin.Log;
            try
            {
                AppearanceCodec.Initialise(Path.Combine(AssetDiskCache.Root, "native"));
                AppearanceTexture.Dxt1 = SystemInfo.SupportsTextureFormat(TextureFormat.DXT1);
                AppearanceTexture.Dxt5 = SystemInfo.SupportsTextureFormat(TextureFormat.DXT5);
                DIYChefPlugin.Log("Appearance textures: DXT1=" + AppearanceTexture.Dxt1 + " DXT5=" + AppearanceTexture.Dxt5);
                PackageStore.Enabled = true;
            }
            catch (Exception error)
            {
                DIYChefPlugin.Warn("Appearance codec unavailable, using local source files: " + error.Message);
            }
            AssetHash.Warning = DIYChefPlugin.Log;
            using (var checksum = AssetHash.Create())
                DIYChefPlugin.Log("Disk cache checksum backend=" + (checksum.IsNative ? "windows-native" : "managed"));
            if (AssetDiskCache.Enabled && Lz4Codec.Initialise(Path.Combine(AssetDiskCache.Root, "native"), DIYChefPlugin.Log))
                AssetDiskCache.StartTextureCompression();
        }

        internal static ChefMeshReplacer.ChefModelType Type(ChefMeshReplacer replacer)
        {
            return (ChefMeshReplacer.ChefModelType)modelType.GetValue(replacer);
        }

        static HatData Hat(Request request)
        {
            if (request.Data == null) return null;
            string name = PlayerHats.Resolve(request.Replacer.gameObject, request.Data.Character.HeadName);
            return DIYChefCustomisation.diyHats.Find(x => x.HatName == "Hat_" + name);
        }

        static ResourceCache Needed(Request request)
        {
            var chef = request.Data.Character as DIYChefAvatarData;
            if (chef != null && !chef.Resources.Ready(request.Type) && !chef.Resources.Failed(request.Type))
                return chef.Resources;
            var hat = Hat(request);
            if (hat != null && hat.prefab == null && !hat.Resources.Failed(request.Type)) return hat.Resources;
            return null;
        }

        internal static bool Wants(ResourceCache resource)
        {
            if (warmups.ContainsKey(resource)) return true;
            foreach (var hat in requestedHats) if (hat.Resources == resource) return true;
            foreach (var request in pending.Values)
            {
                var chef = request.Data.Character as DIYChefAvatarData;
                var hat = Hat(request);
                if ((chef != null && chef.Resources == resource) ||
                    (hat != null && hat.Resources == resource)) return true;
            }
            return false;
        }

        static GameSession.SelectedChefData Resolve(GameSession.SelectedChefData data, ChefMeshReplacer.ChefModelType type)
        {
            var chef = data.Character as DIYChefAvatarData;
            return chef != null && !chef.Resources.Ready(type) ?
                new GameSession.SelectedChefData(chef.template, data.Colour) : data;
        }

        internal static bool Submit(FrontendChef view, GameSession.SelectedChefData data, bool force)
        {
            if (data == null || data.Character == null) return true;
            var replacer = view.GetComponent<ChefMeshReplacer>();
            if (replacer == null) return true; // Original Awake will initialize it.
            int id = replacer.GetInstanceID();
            Request previous;
            pending.TryGetValue(id, out previous);
            var request = new Request { View = view, Replacer = replacer, Data = data,
                Force = force, Type = Type(replacer) };
            // Repeated lobby refreshes must not reset input-to-display timing.
            if (previous != null && previous.Data.Character == data.Character && previous.Data.Colour == data.Colour)
                request.Timer = previous.Timer;
            pending.Remove(id); // Includes switching back to a stock chef.
            if (Needed(request) == null && Resolve(data, request.Type) == data) return true;
            bool first = replacer.ChefModel == null || replacer.GetChefData() == null;
            bool playerMenu = replacer.GetComponent<UIPlayerMenuBehaviour>() != null;
            // An initialized lobby card can keep drawing its current chef during a switch.
            if ((first || (!playerMenu && request.Type == ChefMeshReplacer.ChefModelType.UI)) &&
                replacer.GetComponent<ChefGridPortraitActor>() == null)
            {
                // A pending request tells EnsureImmediate to show the template. For the
                // local lobby's first DIY model, finish the warmup before the first draw.
                if (!playerMenu && request.Type == ChefMeshReplacer.ChefModelType.FrontEnd &&
                    data.Character is DIYChefAvatarData)
                {
                    var owner = replacer.GetComponent<PlayerHatOwner>();
                    if (owner != null && owner.User != null && owner.User.IsLocal) return true;
                }
                if (PackageStore.Enabled)
                {
                    request.Force = true;
                    pending[id] = request;
                }
                return true;
            }
            if (playerMenu) request.Force = true;
            pending[id] = request;
            return false; // No original setter state is changed; old model keeps animating.
        }

        internal static void Cancel(ChefMeshReplacer replacer)
        {
            if (replacer == null) return;
            pending.Remove(replacer.GetInstanceID());
            if (!preparingUI && active != null && !Wants(active)) CancelWork();
        }

        internal static bool IsPending(ChefMeshReplacer replacer)
        {
            return pending.ContainsKey(replacer.GetInstanceID());
        }

        internal static bool HasPendingExcept(ChefMeshReplacer replacer)
        {
            foreach (var request in pending.Values)
                if (request.Replacer != replacer) return true;
            return false;
        }

        internal static void EnsureImmediate(ref GameSession.SelectedChefData data, ChefMeshReplacer replacer)
        {
            if (data == null) return;
            var request = new Request { Data = data, Replacer = replacer, Type = Type(replacer) };
            var resource = Needed(request);
            if (resource == null)
            {
                data = Resolve(data, request.Type);
                return;
            }
            if (request.Type == ChefMeshReplacer.ChefModelType.InGame && resource.IsHat && replacer.GetComponent<LiveChefAppearance>() != null)
            {
                if (resource.Hat != null) RequestHat(resource.Hat);
                return;
            }
            if (PackageStore.Enabled && pending.ContainsKey(replacer.GetInstanceID()))
            {
                // The first native setter can initialize the view with the official template.
                // Apply the pending custom model once the worker finishes.
                data = Resolve(data, request.Type);
                return;
            }
            var timer = Stopwatch.StartNew();
            // Finish an in-flight warmup of the same variant without restarting its import.
            if (active != resource || activeType != request.Type) CancelWork();
            while ((resource = Needed(request)) != null)
            {
                if (work == null) StartWork(resource, request.Type);
                while (work != null)
                {
                    Advance();
                    if (work != null && ResourceCache.Worker != null && !ResourceCache.Worker.Completed)
                    {
                        // A synchronous load also has to release completed upgrades holding pixel buffers.
                        TextureUpgrade.Update(active, false);
                        Thread.Sleep(1);
                    }
                }
            }
            data = Resolve(data, request.Type);
            DIYChefPlugin.Log(request.Type + " synchronous compatibility waitMs=" + timer.Elapsed.TotalMilliseconds.ToString("F2"));
        }

        static void StartWork(ResourceCache resource, ChefMeshReplacer.ChefModelType type, bool preload = false)
        {
            active = resource; activeType = type;
            workTicks = 0;
            preparingUI = preload;
            work = resource.Prepare(type, preload);
        }

        static void Advance()
        {
            long start = Stopwatch.GetTimestamp();
            try
            {
                if (work.MoveNext()) return;
                DIYChefPlugin.Log("PrepareCost " + active.Name + "/" + activeType + " mainThreadMs=" +
                    ((workTicks + Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency).ToString("F2"));
                (work as IDisposable)?.Dispose();
                work = null; active = null; preparingUI = false;
            }
            catch (Exception ex)
            {
                if (preparingUI)
                {
                    DIYChefPlugin.Log("Deferred UI " + active.Name + ": " + ex.Message);
                    CancelWork();
                    return;
                }
                if (!active.Imported) active.ImportFailed = true;
                else active.FailedModels.Add(activeType);
                DIYChefPlugin.Log("Loading failed chef=" + active.Name + " resource=" + active.Path +
                    " model=" + activeType + " stage=prepare: " + ex);
                CancelWork();
            }
            finally { workTicks += Stopwatch.GetTimestamp() - start; }
        }

        static void CancelWork()
        {
            if (work != null) (work as IDisposable)?.Dispose();
            work = null; active = null; preparingUI = false;
        }

        internal static void Update()
        {
            if (warmups.Count != 0)
                foreach (var item in warmups.ToArray())
                    if (item.Key.Ready(item.Value) || item.Key.Failed(item.Value) ||
                        (item.Value == ChefMeshReplacer.ChefModelType.UI && item.Key.References == 0))
                        warmups.Remove(item.Key);
            requestedHats.RemoveWhere(hat => hat.prefab != null || hat.Resources.Failed(ChefMeshReplacer.ChefModelType.FrontEnd));
            foreach (var item in pending.ToArray())
                if (item.Value.View == null || item.Value.Replacer == null ||
                    !item.Value.View.isActiveAndEnabled)
                    pending.Remove(item.Key);

            if (preparingUI)
            {
                bool same = pending.Count == 1 && pending.Values.Any(r =>
                    r.Type == activeType && Needed(r) == active);
                if (!ChefUiCache.CanPrepare || (pending.Count != 0 && !same) || requestedHats.Count != 0 || warmups.Count != 0)
                    CancelWork();
            }
            else if (active != null && !Wants(active)) CancelWork();
            if (work == null)
            {
                foreach (var request in pending.Values)
                {
                    var needed = Needed(request);
                    if (needed == null) continue;
                    StartWork(needed, request.Type);
                    break;
                }
                if (work == null)
                    foreach (var hat in requestedHats)
                    {
                        StartWork(hat.Resources, ChefMeshReplacer.ChefModelType.FrontEnd);
                        break;
                    }
                if (work == null)
                    foreach (var item in warmups)
                    {
                        StartWork(item.Key, item.Value);
                        break;
                    }
                if (work == null && pending.Count == 0)
                {
                    var next = ChefUiCache.Take();
                    if (next != null) StartWork(next, ChefMeshReplacer.ChefModelType.UI, true);
                }
            }
            var slice = Stopwatch.StartNew();
            // No fixed "one operation per frame" latency; consume up to 3 ms of ready work.
            while (work != null && slice.Elapsed.TotalMilliseconds < (preparingUI ? 1 : 3))
            {
                Advance();
                if (ResourceCache.Worker != null && !ResourceCache.Worker.Completed) break;
            }
            foreach (var item in pending.ToArray())
            {
                var request = item.Value;
                if (Needed(request) != null) continue;
                pending.Remove(item.Key);
                Applying = true;
                try
                {
                    var applyTimer = Stopwatch.StartNew();
                    request.View.SetChefData(Resolve(request.Data, request.Type), request.Force);
                    request.View.SetChefHat((HatMeshVisibility.VisState)AccessTools.Field(typeof(FrontendChef), "m_HatState").GetValue(request.View));
                    Capture(request.View);
                    if (Diagnostics) DIYChefPlugin.Log("ApplyCost " + request.Data.Character.HeadName +
                        " elapsedMs=" + applyTimer.Elapsed.TotalMilliseconds.ToString("F2"));
                    Track(request.Replacer, request.Data);
                    if (Diagnostics) ChefDrawProbe.Observe(request.Replacer.ChefModel, request.Data.Character.HeadName, request.Timer);
                    DIYChefPlugin.Log("Apply " + request.Data.Character.HeadName + "/" + request.Type +
                        " inputToApplyMs=" + request.Timer.Elapsed.TotalMilliseconds.ToString("F2"));
                }
                catch (Exception ex) { DIYChefPlugin.Log("Apply failed " + request.Data.Character.HeadName + ": " + ex); }
                finally { Applying = false; }
            }
            TextureUpgrade.Update(active);
            Trim();
            Sample();
        }

        internal static void Track(ChefMeshReplacer replacer, GameSession.SelectedChefData data)
        {
            if (replacer == null || replacer.ChefModel == null) return;
            var chef = data == null ? null : data.Character as DIYChefAvatarData;
            if (chef != null && chef.GetPrefab(Type(replacer)) != null)
            {
                ResourceUse.Attach(replacer.ChefModel, chef.Resources);
                if (Type(replacer) == ChefMeshReplacer.ChefModelType.InGame)
                    warmups[chef.Resources] = ChefMeshReplacer.ChefModelType.UI;
            }
            else ResourceUse.Attach(replacer.ChefModel, null);
        }

        internal static void Capture(FrontendChef view)
        {
            if (view.ChefModel == null) return;
            var use = view.ChefModel.GetComponent<ResourceUse>();
            if (use != null) use.CaptureMaterials();
        }

        static void Trim()
        {
            long total = 0, ordinary = 0;
            int chefs = 0;
            long target = Math.Max(1, CacheBudgetMiB) * 1024L * 1024L;
            int limit = Math.Max(1, MaxCachedChefs);
            long combined = ChefUiCache.Enabled ? ChefUiCache.Budget : target;
            foreach (var resource in ResourceCache.All)
            {
                if (resource.Bytes == 0) continue;
                total += resource.Bytes;
                if (ChefUiCache.Retain(resource)) continue;
                ordinary += resource.Bytes;
                if (!resource.IsHat) chefs++;
            }
            if (total <= combined && ordinary <= target && chefs <= limit) return;
            foreach (var resource in ResourceCache.All.Where(x => x.Bytes != 0).OrderBy(x => x.LastUsed))
            {
                if (total <= combined && ordinary <= target && chefs <= limit) break;
                if (resource.Bytes == 0 || resource.References != 0 || resource == active || Wants(resource)) continue;
                if (ChefUiCache.Retain(resource))
                {
                    if (total <= combined) continue;
                }
                else
                {
                    ordinary -= resource.Bytes;
                    if (!resource.IsHat) chefs--;
                }
                DIYChefPlugin.Log("Evict " + resource.Name + " bytes=" + resource.Bytes + " reason=cache-budget");
                total -= resource.Bytes;
                resource.Evict();
                // Spread a large batch of Unity destruction over several frames.
                if (chefs > limit + 2L) break;
            }
        }

        static void Sample()
        {
            if (!Diagnostics) return;
            frames.Add(Time.unscaledDeltaTime * 1000);
            if (Time.realtimeSinceStartup < nextReport) return;
            nextReport = Time.realtimeSinceStartup + 5;
            frames.Sort();
            try
            {
                DIYChefPlugin.Log("Sample frames=" + frames.Count +
                        " p95Ms=" + frames[(frames.Count - 1) * 95 / 100].ToString("F2") +
                        " maxMs=" + frames[frames.Count - 1].ToString("F2") +
                        ProcessMemory.Read() +
                        " cacheBytes=" + ResourceCache.All.Sum(x => x.Bytes) +
                        " temporaryBytes=" + ((ResourceCache.Worker != null && ResourceCache.Worker.Data != null ? ResourceCache.Worker.Data.Bytes : 0) +
                            AssetDiskCache.PendingWriteBytes + ChefGridPortraitCache.PendingWriteBytes) +
                        " nativePixelBytes=" + NativePixelBuffer.AllocatedBytes +
                        " pinned=" + ResourceCache.All.Count(x => x.References > 0) +
                        " budgetBlockedByPins=" + (ResourceCache.All.Sum(x => x.Bytes) >
                            (ChefUiCache.Enabled ? ChefUiCache.Budget : Math.Max(1, CacheBudgetMiB) * 1024L * 1024L)) +
                        " pending=" + pending.Count + " active=" + (active == null ? "-" : active.Name));
            }
            catch (Exception ex) { DIYChefPlugin.Log("Memory sample unavailable: " + ex.Message); }
            frames.Clear();
        }

        internal static void Shutdown()
        {
            TextureUpgrade.Shutdown();
            AssetDiskCache.StopTextureCompression();
            pending.Clear(); requestedHats.Clear(); warmups.Clear(); CancelWork();
            ChefSelectionMenu.Clear();
            DIYChefCustomisation.Shutdown();
            foreach (var resource in ResourceCache.All) if (resource.References == 0) resource.Evict();
        }
    }

    // Callback records a frame rendered by a camera, rather than only a model assignment.
    public sealed class ChefDrawProbe : MonoBehaviour
    {
        sealed class Observation
        {
            internal Stopwatch Timer;
            internal string Chef;
            internal bool Reported;
        }
        Observation observation;
        Camera seenBy;
        internal static void Observe(GameObject model, string chef, Stopwatch timer)
        {
            if (model == null) return;
            var observation = new Observation { Timer = timer, Chef = chef };
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var probe = renderer.GetComponent<ChefDrawProbe>() ?? renderer.gameObject.AddComponent<ChefDrawProbe>();
                probe.observation = observation;
            }
        }
        void OnEnable() { Camera.onPostRender += AfterCamera; }
        void OnDisable() { Camera.onPostRender -= AfterCamera; seenBy = null; }
        void OnWillRenderObject() { if (observation != null && !observation.Reported) seenBy = Camera.current; }
        void AfterCamera(Camera camera)
        {
            if (observation == null || observation.Reported || seenBy != camera) return;
            observation.Reported = true;
            DIYChefPlugin.Log("FirstCameraRender " + observation.Chef + " inputToRenderMs=" +
                observation.Timer.Elapsed.TotalMilliseconds.ToString("F2") + " frame=" + Time.frameCount);
            observation = null; seenBy = null;
        }
    }
}
