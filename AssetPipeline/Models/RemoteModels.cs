using System;
using System.IO;

namespace OC2DIYChef
{
    // Remote names are synthesized from digests. They never enter the local
    // directory catalog, preferences, or selectable hat list.
    internal static class RemoteModels
    {
        static RawResources Read(PackageReference item, string hat, Func<bool> cancel)
        {
            var bytes = PackageStore.Read(PackageStore.PathFor(item.Hash, true), item.Hash)
                ?? PackageStore.Read(PackageStore.PathFor(item.Hash, false), item.Hash);
            if (bytes == null) throw new IOException("Package unavailable");
            string body;
            return AppearancePackage.Decode(bytes, item.Hash, item.Source, hat,
                DIYChefAvatarData.AllowsPart, cancel, out body);
        }

        internal static int Chef(PackageReference item, string body)
        {
            string name = "Chef_@room_" + PackageStore.FileKey(item.Hash);
            var list = DIYChefCustomisation.diyChefs;
            var existing = list.Find(x => x.DirectoryKey == null && x.HeadName == name);
            if (existing != null) return existing.LocalID;
            var template = Array.Find(GameUtils.GetAvatarDirectoryData().Avatars, x => x.HeadName == body);
            if (template == null) return ChefIdentity.Missing;
            var chef = UnityEngine.ScriptableObject.CreateInstance<DIYChefAvatarData>();
            chef.name = chef.HeadName = name;
            chef.template = template;
            chef.ColourisationMode = template.ColourisationMode;
            chef.Resources = new ResourceCache(name, null, false) { Chef = chef,
                PackageHash = item.Hash, ReadRemote = cancel => Read(item, null, cancel) };
            chef.LocalID = list.Count;
            list.Add(chef);
            return chef.LocalID;
        }

        internal static string Hat(PackageReference item)
        {
            string key = "@room_" + PackageStore.FileKey(item.Hash);
            string name = "Hat_" + key;
            var list = DIYChefCustomisation.diyHats;
            if (list.Exists(x => x.Downloaded && x.HatName == name)) return key;
            var hat = UnityEngine.ScriptableObject.CreateInstance<HatData>();
            hat.name = hat.HatName = name;
            hat.sourceName = key;
            hat.Downloaded = true;
            hat.Resources = new ResourceCache(name, null, true) { Hat = hat,
                PackageHash = item.Hash, ReadRemote = cancel => Read(item, key, cancel) };
            list.Add(hat);
            return key;
        }
    }
}
