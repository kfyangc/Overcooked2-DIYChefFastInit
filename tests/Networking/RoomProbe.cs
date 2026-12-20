using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using Steamworks;

namespace OC2DIYChef.Research
{
    // One simulated client runs the production package scheduler, channel, file
    // cache and codecs. Its two neighbours only see each other through this client.
    internal static class RoomProbe
    {
        internal static void CheckProtocols(AppearanceSource source)
        {
            bool share = true;
            var room = new RoomPackages(22, 512, (key, hat) => share);
            var chef = new DIYChefAvatarData { Resources = new ResourceCache { Source = source } };
            DIYChefCustomisation.Catalog.Installed.Add("test", chef);
            try
            {
                var snapshot = new AppearanceSnapshot { Session = 22, Revision = 1 };
                snapshot.Slots.Add(new AppearanceSlot { Chef = source.Hash, SlotHat = "", ChefHat = "", DefaultHat = "" });
                var peers = new Dictionary<ulong, PeerAppearance>();
                foreach (byte protocol in new byte[] { 1, 2 })
                {
                    var member = new PeerAppearance();
                    member.Observe(new AppearanceSnapshot { Session = protocol, Revision = 1 }.Encode(protocol));
                    peers.Add(protocol, member);
                }
                foreach (bool enabled in new[] { true, false })
                {
                    share = enabled;
                    room.Poll(new CSteamID(5), snapshot, peers, 0);
                    foreach (string key in new[] { "oc2.diychef.packages", "oc2.diychef.packages.v2" })
                    {
                        var refs = PackageReference.Decode(22, snapshot, SteamMatchmaking.Published[key]);
                        string expected = key.EndsWith(".v2") ? source.PackageHash : source.ProtocolV1PackageHash;
                        if (!share || expected == null)
                        {
                            if (refs.Count != 0) throw new Exception("unexpected package declaration");
                        }
                        else if (refs[source.Hash].Hash != expected) throw new Exception("wrong package protocol");
                    }
                }
            }
            finally
            {
                room.Close();
                DIYChefCustomisation.Catalog.Installed.Remove("test");
            }
        }

        internal static void Run(byte[] data, string hash, string source, byte protocol = 2)
        {
            string old = AssetDiskCache.Root;
            string root = Path.Combine(old, "room-" + Guid.NewGuid().ToString("N"));
            try
            {
                AssetDiskCache.Root = root;
                var first = new RoomTransfer(101, 512, (id,b,n) => SteamNetworking.Enqueue(1,b,n), Console.WriteLine);
                var last = new RoomTransfer(103, 512, (id,b,n) => SteamNetworking.Enqueue(3,b,n), Console.WriteLine);
                bool sharing = true;
                var middle = new RoomPackages(102, 512, (key, hat) => sharing);
                var author = new AppearanceSnapshot { Session = 101, Revision = 1 };
                author.Slots.Add(new AppearanceSlot { Chef = source, ChefHat = "", SlotHat = "None", DefaultHat = "" });
                var members = new Dictionary<ulong, PeerAppearance> { {1, new PeerAppearance()}, {3, new PeerAppearance()} };
                members[1].Observe(author.Encode(protocol));
                members[3].Observe(new AppearanceSnapshot { Session = 103, Revision = 1 }.Encode());
                SteamMatchmaking.Map = PackageReference.Encode(author, key => hash);
                var neighbour = new Dictionary<ulong, ulong> { {2, 102} };
                first.Room(neighbour, new[] { hash });
                last.Room(neighbour, new[] { hash });
                first.Provide(hash, data);
                bool received = false;
                last.Completed = (key, bytes) => received = key == hash && AppearancePackage.Digest(bytes) == hash;
                last.Request(hash, 1, 0);
                var lobby = new CSteamID(5);
                double now = 0;
                SteamNetworking.Emit = (id,b,n) => (id == 1 ? first : last).Receive(2, b, n, now);
                for (int i = 0; i < 2000 && !received; i++)
                {
                    now = i * 0.01;
                    if (i % 10 == 0) middle.Poll(lobby, null, members, now);
                    first.Tick(now, false);
                    last.Tick(now, false);
                    middle.Pump(now);
                    Thread.Sleep(2);
                }
                if (!received || middle.Chef(1, source) != 77 || first.SentBytes == 0)
                    throw new Exception("room forward failed");
                // The same author keeps advertising this package throughout.
                sharing = false;
                middle.Poll(lobby, null, members, now);
                received = false;
                last.Request(hash, 2, now);
                for (int i = 0; i < 200; i++)
                {
                    now += 0.01;
                    last.Tick(now, false);
                    middle.Pump(now);
                }
                if (received || middle.Chef(1, source) != 77)
                    throw new Exception("revocation must stop sharing without losing local display");
                sharing = true;
                middle.Poll(lobby, null, members, now);
                for (int i = 0; i < 2000 && !received; i++)
                {
                    now += 0.01;
                    last.Tick(now, false);
                    middle.Pump(now);
                }
                if (!received) throw new Exception("verified package not relayed after sharing resumes");
                Console.WriteLine("PASS same-room relay after sharing resumes");
                var cache = new OnlineCache(root);
                if (cache.Read(hash) == null) throw new Exception("no reusable package");
                author.Revision++;
                author.Slots.Clear();
                members[1].Observe(author.Encode(protocol));
                middle.Poll(lobby, null, members, now + 1);
                if (middle.Chef(1, source) != ChefIdentity.Missing) throw new Exception("stale model");
                middle.Close();
                Console.WriteLine("PASS actual x86 package forwarded through third peer, cache and stale revision");
            }
            finally
            {
                AssetDiskCache.Root = old;
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}

namespace Steamworks
{
    internal struct CSteamID
    {
        internal ulong m_SteamID;
        internal CSteamID(ulong value) { m_SteamID = value; }
    }
    internal enum EP2PSend { k_EP2PSendReliable }
    internal struct P2PSessionState_t { internal int m_nBytesQueuedForSend; }
    internal static class SteamNetworking
    {
        static readonly Queue<KeyValuePair<ulong, byte[]>> packets = new Queue<KeyValuePair<ulong, byte[]>>();
        internal static Action<ulong, byte[], int> Emit;
        internal static bool Enqueue(ulong peer, byte[] bytes, int n)
        {
            byte[] copy = new byte[n];
            Buffer.BlockCopy(bytes, 0, copy, 0, n);
            packets.Enqueue(new KeyValuePair<ulong, byte[]>(peer, copy));
            return true;
        }
        internal static bool IsP2PPacketAvailable(out uint length, int channel)
        {
            length = packets.Count == 0 ? 0 : (uint)packets.Peek().Value.Length;
            return length > 0;
        }
        internal static bool ReadP2PPacket(byte[] bytes, uint capacity, out uint length, out CSteamID id, int channel)
        {
            var entry = packets.Dequeue();
            id = new CSteamID(entry.Key);
            length = (uint)entry.Value.Length;
            entry.Value.CopyTo(bytes, 0);
            return true;
        }
        internal static bool SendP2PPacket(CSteamID id, byte[] bytes, uint n, EP2PSend mode, int channel)
        { Emit(id.m_SteamID, bytes, (int)n); return true; }
        internal static bool GetP2PSessionState(CSteamID peer, out P2PSessionState_t state)
        { state = new P2PSessionState_t { m_nBytesQueuedForSend = 0 }; return true; }
    }
    static class SteamMatchmaking
    {
        internal static string Map;
        internal static readonly Dictionary<string, string> Published = new Dictionary<string, string>();
        internal static string GetLobbyMemberData(CSteamID room, CSteamID peer, string key)
        { return peer.m_SteamID == 1 ? Map : ""; }
        internal static void SetLobbyMemberData(CSteamID room, string key, string value) { Published[key] = value; }
    }
}

namespace OC2DIYChef
{
    static class PlayerHats { internal const string Inherit = "@default"; }
    static class DIYChefPlugin
    {
        internal static void Log(string value) { Console.WriteLine(value); }
        internal static void Warn(string value) { throw new Exception(value); }
    }
    sealed class ResourceCache
    {
        internal static List<ResourceCache> All = new List<ResourceCache>();
        internal string PackageHash = null;
        internal int References = 0;
        internal AppearanceSource Source = null;
        internal bool OriginalFirst = true, Imported = true;
        internal int Uploaded;
        internal string Name { get { return Path; } }
        internal string Path { get { return Source.DirectoryPath; } }
        internal bool IsHat { get { return Source.Hat != null; } }
        internal void ReplaceOriginal(string key, CachedTexture texture)
        {
            if (texture.Width > 2048 || texture.Height > 2048 || texture.NativePixels == null)
                throw new Exception("invalid prepared texture " + key);
            Uploaded++;
        }
    }
    sealed class DIYChefAvatarData
    {
        internal ResourceCache Resources = null;
        internal static bool AllowsPart(string key) { return true; }
    }
    static class ChefLoading { internal static bool Wants(ResourceCache resource) { return false; } }
    static class DIYChefCustomisation
    {
        internal static class Catalog
        {
            internal static Dictionary<string, DIYChefAvatarData> Installed = new Dictionary<string, DIYChefAvatarData>();
        }
        internal static List<DIYChefAvatarData> diyHats = new List<DIYChefAvatarData>();
    }
    static class RemoteModels
    {
        internal static int Chef(PackageReference item, string body) { return body == "Chef_Base" ? 77 : -1; }
        internal static string Hat(PackageReference item) { return ""; }
    }
}
