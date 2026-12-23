using System;
using System.Collections.Generic;
using System.IO;
using OC2DIYChef;

static class AppearanceRegression
{
    internal static void Check(bool valid, string scenario)
    {
        if (!valid) throw new Exception(scenario);
    }

    static AppearanceSource Sample(string root, string body = "Chef_Base")
    {
        Directory.CreateDirectory(root);
        foreach (string file in new[] { "Head.obj", "Body_Top.obj", "t_Head.png", "m_Head.txt" })
            File.WriteAllText(Path.Combine(root, file), "test");
        return new AppearanceSource(root, body, null, key => key == "Head" || key == "Body_Top");
    }

    static void Sources(string root)
    {
        var a = Sample(Path.Combine(root, "A"));
        var b = Sample(Path.Combine(root, "B"));
        File.WriteAllText(Path.Combine(b.DirectoryPath, "INFO"), "ID=7");
        File.WriteAllText(Path.Combine(b.DirectoryPath, "t_Unused.png"), "other");
        File.WriteAllText(Path.Combine(b.DirectoryPath, "Preview.obj"), "other");
        string original = a.Compute();
        Check(original == b.Compute(), "ignore unrelated files, folder and ID");
        Check(original != Sample(b.DirectoryPath, "Chef_Other").Compute(), "resolved body");
        foreach (string file in new[] { "Head.obj", "t_Head.png", "m_Head.txt" })
        {
            string path = Path.Combine(b.DirectoryPath, file);
            File.WriteAllText(path, "edit");
            Check(original != b.Compute(), file);
            File.WriteAllText(path, "test");
        }
        File.WriteAllText(Path.Combine(b.DirectoryPath, "t_Body.png"), "test");
        Check(original != b.Compute(), "effective fallback changes even if bytes coincide");
        File.WriteAllText(Path.Combine(b.DirectoryPath, "Body_Top.obj"), "");
        string empty = b.Compute();
        File.Delete(Path.Combine(b.DirectoryPath, "Body_Top.obj"));
        Check(empty != b.Compute(), "empty mesh differs from absent mesh");

        var hats = new List<AppearanceSource>();
        foreach (string name in new[] { "HatOne", "HatTwo" })
        {
            string dir = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
            foreach (string file in new[] { name + ".obj", "t_" + name + ".png", "m_" + name + ".txt" })
                File.WriteAllText(Path.Combine(dir, file), "same");
            hats.Add(new AppearanceSource(dir, null, name, null));
        }
        Check(hats[0].Compute() == hats[1].Compute(), "renamed hats");
        File.WriteAllText(Path.Combine(hats[1].DirectoryPath, "HatTwo.obj"), "edit");
        Check(hats[0].Compute() != hats[1].Compute(), "hat mesh changes");

        var cold = new SourceIndex(new[] { a, b }, root);
        Check(a.Hash == null, "no blocking scan at construction");
        cold.Scan();
        string index = Path.Combine(root, "catalog", "sources.tsv");
        Check(File.Exists(index) && a.Hash == original, "cold index");
        string mesh = Path.Combine(a.DirectoryPath, "Head.obj");
        DateTime stamp = File.GetLastWriteTimeUtc(mesh);
        File.WriteAllText(mesh, "edit");
        File.SetLastWriteTimeUtc(mesh, stamp);
        var current = new AppearanceSource(a.DirectoryPath, a.Body, null, k => true);
        var warm = new SourceIndex(new[] { b, current }, root);
        warm.Prioritize(original);
        warm.Scan();
        Check(current.Hint == original && current.Hash != null && current.Hash != original, "same-size same-time edit");
        File.WriteAllText(index, "broken");
        new SourceIndex(new[] { current }, root).Scan();
        Check(File.ReadAllText(index).Contains(current.Hash), "repair index");
        Console.WriteLine("PASS source manifests and index recovery");
    }

    static void Snapshots()
    {
        string hash = Convert.ToBase64String(new byte[32]);
        var snapshot = new AppearanceSnapshot();
        for (byte i = 0; i < 4; i++)
            snapshot.Slots.Add(new AppearanceSlot { Machine = 1, Engagement = (byte)(i / 2), Split = (byte)(i % 2),
                Chef = hash, SlotHat = hash, ChefHat = hash, DefaultHat = hash, Official = 8 });
        var publisher = new AppearancePublisher(10);
        string first = publisher.Update(snapshot, false, 0);
        Check(first.Length <= 768, "bounded four-player snapshot");
        var mixed = new PeerAppearance();
        string v1 = snapshot.Encode(AppearanceSnapshot.ProtocolV1);
        mixed.Observe(null, v1);
        Check(mixed.Current.Protocol == 1, "v1-only member");
        mixed.Observe(first, v1);
        Check(mixed.Current.Protocol == 2, "prefer v2 for matching revision");
        mixed.Observe(null, v1);
        Check(mixed.Current.Protocol == 2, "late v1 update cannot downgrade v2");
        mixed.Observe(first, new AppearanceSnapshot { Session = 11, Revision = 1 }.Encode(1));
        Check(mixed.Current.Session == 11 && mixed.Current.Protocol == 1, "v1 reconnect after v2");
        var peer = new PeerAppearance();
        peer.Observe(first);
        Check(peer.Current.Slots.Count == 4 && peer.Current.Slots[1].Key != peer.Current.Slots[0].Key,
            "late join and split identity");
        snapshot.Slots[1].SlotHat = "Santa";
        Check(publisher.Update(snapshot, true, 1) == null, "preview blocked");
        snapshot.Slots[1].SlotHat = hash;
        Check(publisher.Update(snapshot, false, 2) == null, "cancel does not publish");
        snapshot.Slots[1].SlotHat = "Santa";
        Check(publisher.Update(snapshot, false, 3) == null, "defer quick switch");
        snapshot.Slots[1].SlotHat = "None";
        Check(publisher.Update(snapshot, false, 3.1) == null, "merge consecutive changes");
        string second = publisher.Update(snapshot, false, 3.4);
        peer.Observe(second);
        peer.Observe(first);
        Check(peer.Current.Revision == 2 && peer.Current.Slots[1].SlotHat == "None" &&
            peer.Current.Slots[0].SlotHat == hash, "ignore stale revision, preserve independent hats");
        string reconnect = new AppearancePublisher(11).Update(snapshot, false, 4);
        peer.Observe(reconnect);
        peer.Observe(second);
        Check(peer.Current.Session == 11 && peer.Current.Revision == 1, "ignore previous session");
        foreach (int i in new[] { 0, 1 })
        {
            var incompatible = Convert.FromBase64String(first);
            if (i == 1) incompatible[i] = 1;
            else incompatible[i]++;
            peer.Observe(Convert.ToBase64String(incompatible));
            Check(peer.Current == null, "version mismatch");
        }
        Check(AppearanceSnapshot.Decode(first.Substring(0, first.Length - 4)) == null &&
            AppearanceSnapshot.Decode(first + "aaaa") == null && AppearanceSnapshot.Decode("???") == null,
            "malformed snapshots rejected");
        snapshot.Slots[0] = snapshot.Slots[1];
        Check(AppearanceSnapshot.Decode(snapshot.Encode()) == null, "duplicate slots rejected");
        Console.WriteLine("PASS snapshots, preview gating, revisions and reconnect, max sample " + first.Length);
    }

    static void Cache(string root)
    {
        byte[] a = {1,2,3}, b = {4,5,6}, c = {7,8,9};
        string first = AppearancePackage.Digest(a), second = AppearancePackage.Digest(b), third = AppearancePackage.Digest(c);
        var cache = new OnlineCache(root, 6);
        Check(cache.Store(first, a) && cache.Store(second, b), "within budget");
        cache.StoreTexture(third, 3, path => { throw new Exception("derived file displaced a package"); });
        var expanded = new OnlineCache(root, 9);
        string texture = null;
        expanded.StoreTexture(third, 3, path => { texture = path; File.WriteAllBytes(path, c); });
        Check(texture == Path.Combine(root, "dxt", PackageStore.FileKey(third) + ".dxt"), "shared DXT directory");
        Check(texture != null && File.Exists(texture) && expanded.Store(third, c) && !File.Exists(texture)
            && cache.Read(second) != null && cache.Read(first) != null, "discard derived files before packages");
        File.Delete(Path.Combine(root, "online", PackageStore.FileKey(third) + ".pkg"));
        cache = new OnlineCache(root, 6);
        Check(cache.Read(first)[0] == 1, "restart reuse");
        cache.Pin(new[] { first });
        Check(cache.Store(third, c) && cache.Read(second) == null && cache.Read(first) != null, "evict idle, keep pinned");
        cache.Pin(new[] { first, third });
        Check(!cache.Store(second, b) && !cache.Store(first, b), "reject pressure and mismatched payload");
        cache.Pin(new string[0]);
        File.SetLastWriteTimeUtc(Path.Combine(root, "online", PackageStore.FileKey(third) + ".pkg"), DateTime.UtcNow.AddDays(-1));
        Check(cache.Store(second, b) && cache.Read(third) == null, "least recently used");
        var snapshot = new AppearanceSnapshot { Session = 42, Revision = 9 };
        for (byte i = 0; i < 4; i++)
            snapshot.Slots.Add(new AppearanceSlot { Engagement = i, Chef = first, SlotHat = second,
                ChefHat = second, DefaultHat = second });
        string links = PackageReference.Encode(snapshot, hash => hash == first ? third : second);
        Check(links.Length <= 700 && PackageReference.Decode(12, snapshot, links)[first].Hash == third,
            "package hash bound to original member snapshot");
        string filtered = PackageReference.Encode(snapshot, (source, isHat) => isHat ? second : null);
        var decodedFiltered = PackageReference.Decode(12, snapshot, filtered);
        Check(!decodedFiltered.ContainsKey(first) && decodedFiltered.ContainsKey(second) && decodedFiltered[second].Hash == second,
            "private chef omitted as zero digest while public hat remains shareable");
        snapshot.Revision++;
        Check(PackageReference.Decode(12, snapshot, links).Count == 0, "reject stale supplemental metadata");
        Console.WriteLine("PASS online cache restart, quota, pins and package declarations");
    }

    static void Notices(string root)
    {
        AssetDiskCache.Root = root;
        foreach (string body in new[] { "Chef_Transfer", "Chef_Decoded" })
        {
            var source = Sample(Path.Combine(root, body), body);
            for (int i = 0; i < 2; i++)
                try { PackageStore.Load(source, null, i == 0); throw new Exception("invalid package published"); }
                catch (AppearanceLimitException) { }
            var notice = AppearanceNotice.Take();
            Check(notice != null && notice.Name == body && notice.Cause == (body == "Chef_Transfer" ?
                AppearanceNotice.Reason.Transfer : AppearanceNotice.Reason.Decoded), "limit warning with resource name");
            Check(source.PackageHash == null && AppearanceNotice.Take() == null, "warn only once across preparation paths");
        }
        Console.WriteLine("PASS transfer and decode limit notices");
    }

    static void Main()
    {
        string root = Path.Combine(Path.GetTempPath(), "appearance-" + Guid.NewGuid().ToString("N"));
        try { Sources(root); Snapshots(); TransferRegression.Run(); Cache(root); Notices(root); }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
