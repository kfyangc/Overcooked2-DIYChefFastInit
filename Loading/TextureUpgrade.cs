using System;
using System.Collections.Generic;

namespace OC2DIYChef
{
    // One background conversion and at most one Unity upload per frame. The
    // original can keep rendering while an active room reads the same package.
    internal static class TextureUpgrade
    {
        static readonly List<ResourceCache> pending = new List<ResourceCache>();
        static ResourceCache target;
        static AppearanceSource source;
        static ImportWorker worker;
        static Queue<string> keys;

        internal static void Enqueue(ResourceCache resource)
        {
            if (resource != target && !pending.Contains(resource)) pending.Add(resource);
        }

        internal static void Forget(ResourceCache resource)
        {
            pending.Remove(resource);
            if (target != resource) return;
            target = null;
            source = null;
            keys = null;
            worker.Cancel();
        }

        internal static void Shutdown()
        {
            pending.Clear();
            if (target != null) Forget(target);
        }

        static void Start()
        {
            if (pending.Count == 0) return;
            int index = pending.FindLastIndex(x => x.References > 0);
            if (index < 0) index = pending.Count - 1;
            var resource = pending[index];
            pending.RemoveAt(index);
            if (!resource.Imported || !resource.OriginalFirst || resource.Source == null) return;
            var captured = resource.Source;
            target = resource;
            source = captured;
            worker = new ImportWorker(resource.Path, resource.IsHat, DIYChefAvatarData.AllowsPart);
            worker.ReadPackage = cancelled => PackageStore.Load(captured, cancelled);
            worker.Start();
        }

        internal static void Update(ResourceCache active, bool allowStart = true)
        {
            if (worker != null && !worker.Completed) return;
            if (target == null)
            {
                worker = null;
                if (allowStart) Start();
                return;
            }
            if (target == active) return;
            if (!target.Imported || !target.OriginalFirst || target.Source != source)
            {
                var previous = target;
                Forget(previous);
                if (previous.Imported && previous.OriginalFirst) Enqueue(previous);
                return;
            }
            try
            {
                if (worker.Error != null) throw worker.Error;
                var raw = worker.Data;
                if (keys == null) keys = new Queue<string>(raw.Textures.Keys);
                if (keys.Count > 0)
                {
                    string key = keys.Dequeue();
                    using (var cached = raw.Textures[key].Cached) target.ReplaceOriginal(key, cached);
                    raw.Textures.Remove(key);
                    if (keys.Count > 0) return;
                }
                target.OriginalFirst = false;
                DIYChefPlugin.Log("Switched local textures to 2048 Q95: " + target.Name);
            }
            catch (Exception error)
            {
                DIYChefPlugin.Warn("Keeping local textures for " + target.Name + ": " + error.Message);
            }
            Forget(target);
        }
    }
}
