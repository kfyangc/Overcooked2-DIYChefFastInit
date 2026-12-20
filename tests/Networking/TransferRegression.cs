using System;
using System.Collections.Generic;
using OC2DIYChef;

static class TransferRegression
{
    sealed class Simulation
    {
        internal double Now;
        internal readonly Dictionary<ulong, RoomTransfer> Nodes = new Dictionary<ulong, RoomTransfer>();
        internal readonly List<string> Events = new List<string>();
        internal readonly Queue<Action> Queue = new Queue<Action>();
        internal Func<ulong, ulong, byte[], bool> Filter = (a,b,bytes) => true;
        internal readonly byte[] Data = new byte[260000];
        internal readonly string Hash;
        internal int Completed;
        internal Simulation()
        {
            new Random(42).NextBytes(Data);
            Hash = AppearancePackage.Digest(Data);
            for (ulong i = 1; i <= 4; i++)
            {
                ulong from = i;
                var node = new RoomTransfer(i+100, 256, (to, raw, length) =>
                {
                    byte[] copy = new byte[length];
                    Buffer.BlockCopy(raw, 0, copy, 0, length);
                    if (Filter(from, to, copy)) Queue.Enqueue(() => Nodes[to].Receive(from, copy, length, Now));
                    return true;
                }, Events.Add);
                node.Completed = (hash, bytes) =>
                {
                    AppearanceRegression.Check(hash == AppearancePackage.Digest(bytes), "only verified bytes");
                    node.Provide(hash, bytes);
                    Completed++;
                };
                Nodes.Add(i, node);
            }
            Refresh(true);
            Nodes[1].Provide(Hash, Data);
        }

        internal void Refresh(bool active, ulong left = 0)
        {
            foreach (var pair in Nodes)
            {
                var members = new Dictionary<ulong, ulong>();
                foreach (ulong id in Nodes.Keys)
                    if (id != pair.Key && id != left && pair.Key != left) members.Add(id, id + 100);
                pair.Value.Room(members, active ? new[] { Hash } : new string[0]);
            }
        }

        internal void Run(double seconds, bool busy = false)
        {
            for (int i = 0; i < seconds * 100; i++)
            {
                Now += 0.01;
                for (int n = Queue.Count; n > 0; n--) Queue.Dequeue()();
                foreach (var node in Nodes.Values) node.Tick(Now, busy);
            }
        }
    }

    internal static void Run()
    {
        Action<bool, string> check = AppearanceRegression.Check;
        var s = new Simulation();
        foreach (ulong peer in new ulong[] { 2, 3, 4 }) s.Nodes[peer].Request(s.Hash, 1, 0);
        s.Run(1);
        check(s.Nodes[1].SentBytes <= 256*1024 && s.Completed == 0, "one budget for three uploads");
        s.Run(5);
        check(s.Completed == 3 && s.Nodes[1].Uploads == 0, "concurrent completion");
        s = new Simulation();
        s.Filter = (a,b,bytes) => !(a == 1 && b == 3 || a == 3 && b == 1);
        s.Nodes[2].Request(s.Hash, 1, 0);
        s.Nodes[3].Request(s.Hash, 1, 0);
        s.Run(6);
        check(s.Completed == 2 && s.Nodes[2].SentBytes > 0, "third peer obtains then forwards verified bytes");
        s = new Simulation();
        s.Nodes[2].Provide(s.Hash, s.Data);
        s.Nodes[3].Request(s.Hash, 1, 0);
        s.Run(.4);
        s.Refresh(true, 1);
        s.Run(6);
        check(s.Completed == 1 && s.Nodes[2].SentBytes > 0, "replace departing provider");
        s = new Simulation();
        s.Filter = (a,b,bytes) => bytes[24] != 5;
        s.Nodes[2].Request(s.Hash, 1, 0);
        s.Run(20);
        check(s.Completed == 1 && s.Events.Contains("ack timeout"), "lost receipt releases sender");
        s = new Simulation();
        s.Filter = (a,b,bytes) => { if (bytes.Length > 64) bytes[64] ^= 1; return true; };
        s.Nodes[2].Request(s.Hash, 1, 0);
        s.Run(6);
        check(s.Completed == 0 && s.Events.Contains("download checksum"), "corrupt bytes rejected");
        s.Refresh(false);
        s.Nodes[2].Request(s.Hash, 1, s.Now);
        s.Run(1);
        check(s.Nodes[2].Pending == null && s.Nodes[1].Uploads == 0, "unreferenced package unavailable");
        s = new Simulation();
        s.Filter = (a,b,bytes) => { bytes[12] ^= 1; return true; };
        s.Nodes[2].Request(s.Hash, 1, 0);
        s.Run(38);
        check(s.Completed == 0 && s.Events.Contains("handshake timeout"), "different room and no provider");
        s = new Simulation();
        s.Filter = (a,b,bytes) => bytes.Length == 64;
        s.Nodes[2].Request(s.Hash, 1, 0);
        s.Run(14);
        check(s.Events.Contains("download data timeout"), "data stall distinguished from handshake");
        s = new Simulation();
        var other = new byte[130000];
        string otherHash = AppearancePackage.Digest(other);
        s.Nodes[1].Room(new Dictionary<ulong, ulong> { { 2, 102 } }, new[] { s.Hash, otherHash });
        s.Nodes[2].Room(new Dictionary<ulong, ulong> { { 1, 101 } }, new[] { s.Hash, otherHash });
        s.Nodes[2].Provide(otherHash, other);
        s.Nodes[1].Request(otherHash, 2, 0);
        s.Nodes[2].Request(s.Hash, 1, 0);
        s.Filter = (a,b,bytes) => s.Now > 6;
        s.Run(10);
        check(s.Completed == 2, "slow handshake and simultaneous opposite directions");

        // Private / non-shareable revocation: peer 1 stops sharing mid-upload while still able to receive other packages.
        s = new Simulation();
        var peer2Pkg = new byte[80000];
        new Random(99).NextBytes(peer2Pkg);
        string peer2Hash = AppearancePackage.Digest(peer2Pkg);
        s.Nodes[1].Room(new Dictionary<ulong, ulong> { { 2, 102 } }, new[] { s.Hash, peer2Hash }, new[] { s.Hash });
        s.Nodes[2].Room(new Dictionary<ulong, ulong> { { 1, 101 } }, new[] { s.Hash, peer2Hash }, new[] { peer2Hash });
        s.Nodes[1].Provide(s.Hash, s.Data);
        s.Nodes[2].Provide(peer2Hash, peer2Pkg);
        s.Nodes[2].Request(s.Hash, 1, 0);
        s.Nodes[1].Request(peer2Hash, 2, 0);
        s.Run(0.3);
        // Revoke s.Hash from peer 1 shareable set mid-transfer.
        s.Nodes[1].Room(new Dictionary<ulong, ulong> { { 2, 102 } }, new[] { s.Hash, peer2Hash }, new string[0]);
        long sentAtRevoke = s.Nodes[1].SentBytes;
        s.Run(4);
        check(s.Nodes[1].Uploads == 0 && s.Nodes[1].SentBytes == sentAtRevoke && s.Completed == 1,
            "revoking shareable hash aborts active upload immediately while keeping own download working");
        // Attempt to Provide a non-shareable package is ignored.
        s.Nodes[1].Provide(s.Hash, s.Data);
        s.Nodes[2].Request(s.Hash, 1, s.Now);
        s.Run(3);
        check(s.Nodes[1].SentBytes == sentAtRevoke && s.Completed == 1,
            "non-shareable package is never offered or uploaded");
        Console.WriteLine("PASS shared upload budget, forwarding, member departure, timeout, revocation and integrity");
    }
}

namespace OC2DIYChef
{
    static class AssetDiskCache { internal static string Root = ""; }
    sealed class RawResources : IDisposable { public void Dispose() { } }
    static class AppearancePackage
    {
        internal const int MaxSize = 8388608;
        internal static byte[] Encode(AppearanceSource source, Func<bool> cancelled)
        {
            if (source.Body == "Chef_Transfer") AppearanceLimitException.CheckTransfer(MaxSize + 1);
            int remaining = 0;
            AppearanceLimitException.Charge(ref remaining, 1);
            throw new Exception("limit not enforced");
        }
        internal static RawResources Decode(byte[] bytes, string hash, string key, string hat, Predicate<string> allowed,
            Func<bool> cancelled, out string body, bool validateOnly = false, Action<byte[]> v1Package = null) { throw new NotSupportedException(); }
        internal static string Digest(byte[] data) { return Convert.ToBase64String(AssetHash.Compute(data)); }
    }
}
