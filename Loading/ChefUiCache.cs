using System.Collections.Generic;

namespace OC2DIYChef
{
    // Cache only locally selectable chefs. No peer downloads or selection changes.
    internal static class ChefUiCache
    {
        static readonly Queue<ResourceCache> queued = new Queue<ResourceCache>();
        static readonly HashSet<ResourceCache> selected = new HashSet<ResourceCache>();
        static readonly List<ResourceCache> prepared = new List<ResourceCache>();
        static int cursor;
        static bool paused;
        static float resumeAt;
        internal static bool Enabled { get; private set; }
        internal static bool CanPrepare { get { return Enabled && !paused; } }
        const long MaxBudget = 512L * 1024 * 1024;
        internal static long Budget { get; private set; }
        static ImportWorker worker;
        static ResourceCache current;

        internal static void Reset()
        {
            queued.Clear();
            selected.Clear();
            prepared.Clear();
            Enabled = false;
            paused = false;
            Budget = MaxBudget;
            cursor = 0;
            if (worker != null) worker.Cancel();
            current = null;
        }

        internal static void Schedule(IEnumerable<DIYChefAvatarData> chefs)
        {
            Reset();
            if (!PackageStore.Enabled) return;
            foreach (var chef in chefs)
                if (chef.Resources.Source != null && selected.Add(chef.Resources)) queued.Enqueue(chef.Resources);
            Enabled = queued.Count != 0;
        }

        internal static bool Retain(ResourceCache resource)
        {
            // All variants share one owner. A FrontEnd-only chef must not fall back
            // to the small ordinary cache just because its UI variant isn't ready.
            return Enabled && selected.Contains(resource);
        }

        static bool CheckMemory()
        {
            string limiting;
            int available = ProcessMemory.AvailableMiB(out limiting);
            if (available < 512)
            {
                if (!paused)
                    DIYChefPlugin.Log("UI preloading paused: " + limiting + " availableMiB=" + available);
                paused = true;
                resumeAt = UnityEngine.Time.realtimeSinceStartup + 3;
                // Release a fraction of the working set before falling back to the small cache.
                if (available < 384 && Enabled)
                {
                    Enabled = false;
                    DIYChefPlugin.Log("UI cache reduced: " + limiting + " availableMiB=" + available);
                    if (current != null)
                    {
                        queued.Enqueue(current);
                        current = null;
                        worker.Cancel();
                    }
                }
                else if (available < 448) Budget = MaxBudget / 2;
            }
            else if (paused && UnityEngine.Time.realtimeSinceStartup >= resumeAt)
            {
                paused = false;
                Enabled = true;
                cursor = 0;
                Budget = MaxBudget;
                DIYChefPlugin.Log("UI preloading resumed: " + limiting + " availableMiB=" + available);
            }
            return available >= 448 && Enabled;
        }

        // Disk-only pass. Validation builds the DXT mip chain and releases each
        // texture immediately, even when the UI has no room for another prefab.
        internal static void Tick(bool idle)
        {
            bool disk = selected.Count != 0 && CheckMemory();
            if (worker != null)
            {
                if (!worker.Completed) return;
                if (current != null && worker.Error != null)
                    DIYChefPlugin.Log("Skipping UI cache for " + current.Name + ": " + worker.Error.Message);
                if (current != null && current.Source.PackageHash != null) prepared.Add(current);
                worker.Cancel();
                current = null;
                worker = null;
            }
            if (!disk || !idle || queued.Count == 0) return;
            var next = queued.Peek();
            var source = next.Source;
            if (source.Hash == null && source.Error == null) return;
            queued.Dequeue();
            if (source.Error != null) return;
            if (source.PackageHash != null) { prepared.Add(next); return; }
            current = next;
            worker = new ImportWorker(next.Path, false, DIYChefAvatarData.AllowsPart);
            worker.ReadPackage = cancelled => PackageStore.Load(source, cancelled, validateOnly: true);
            worker.Start(true);
        }

        // One pass per registration. Do not repeatedly rebuild evicted models.
        internal static ResourceCache Take()
        {
            if (!CanPrepare || cursor >= prepared.Count) return null;
            long used = 0;
            foreach (var resource in ResourceCache.All) used += resource.Bytes;
            if (used >= Budget) return null;
            const ChefMeshReplacer.ChefModelType ui = ChefMeshReplacer.ChefModelType.UI;
            while (cursor < prepared.Count)
            {
                var next = prepared[cursor++];
                if (!next.Ready(ui) && !next.Failed(ui)) return next;
            }
            return null;
        }
    }
}
