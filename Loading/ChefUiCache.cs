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
        internal static bool Enabled { get; private set; }
        internal const long Budget = 512L * 1024 * 1024;
        static ImportWorker worker;
        static ResourceCache current;

        internal static void Reset()
        {
            queued.Clear();
            selected.Clear();
            prepared.Clear();
            Enabled = false;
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
            return Enabled && selected.Contains(resource) &&
                resource.Ready(ChefMeshReplacer.ChefModelType.UI);
        }

        // Disk-only pass. Validation builds the DXT mip chain and releases each
        // texture immediately, even when the UI has no room for another prefab.
        internal static void Tick(bool idle)
        {
            // Stay on the small working set until the next registration or preference reload.
            if (Enabled && !ProcessMemory.HasCacheSpace())
            {
                DIYChefPlugin.Log("UI preloading stopped: low memory");
                Reset();
            }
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
            if (!idle || queued.Count == 0) return;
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
            if (!Enabled || cursor >= prepared.Count) return null;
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
