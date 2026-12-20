using System.Collections.Generic;

namespace OC2DIYChef
{
    // Cache only locally selectable chefs. No peer downloads or selection changes.
    internal static class LobbyChefCache
    {
        static readonly Queue<ResourceCache> queued = new Queue<ResourceCache>();
        static ImportWorker worker;
        static ResourceCache current;

        internal static void Reset()
        {
            queued.Clear();
            if (worker != null) worker.Cancel();
            current = null;
        }

        internal static void Schedule(IEnumerable<DIYChefAvatarData> chefs)
        {
            Reset();
            if (!PackageStore.Enabled) return;
            foreach (var chef in chefs)
                if (chef.Resources.Source != null) queued.Enqueue(chef.Resources);
        }

        // Disk-only pass. Validation builds the DXT mip chain and releases each
        // texture immediately, even when the UI has no room for another prefab.
        internal static void Tick(bool idle)
        {
            if (worker != null)
            {
                if (!worker.Completed) return;
                if (current != null && worker.Error != null)
                    DIYChefPlugin.Log("Skipping lobby cache for " + current.Name + ": " + worker.Error.Message);
                worker.Cancel();
                current = null;
                worker = null;
            }
            if (!idle || queued.Count == 0) return;
            var next = queued.Peek();
            var source = next.Source;
            if (source.Hash == null && source.Error == null) return;
            queued.Dequeue();
            if (source.Error != null || source.PackageHash != null) return;
            current = next;
            worker = new ImportWorker(next.Path, false, DIYChefAvatarData.AllowsPart);
            worker.ReadPackage = cancelled => PackageStore.Load(source, cancelled, validateOnly: true);
            worker.Start(true);
        }
    }
}
