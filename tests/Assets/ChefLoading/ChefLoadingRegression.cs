using System;
using OC2DIYChef;
using UnityEngine;

static class ChefLoadingRegression
{
    static FrontendChef View(bool local)
    {
        var actor = new GameObject();
        actor.AddComponent<ChefMeshReplacer>();
        actor.AddComponent<PlayerHatOwner>().User = new User { IsLocal = local };
        return actor.AddComponent<FrontendChef>();
    }

    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static GameSession.SelectedChefData Pick(ChefAvatarData avatar)
    {
        return new GameSession.SelectedChefData(avatar, new object());
    }

    static void Drain()
    {
        for (int i = 0; i < 5; i++) ChefLoading.Update();
    }

    static void FirstLocal(bool warm, bool force)
    {
        var view = View(true);
        var selected = new DIYChefAvatarData { HeadName = "ArcticFox" };
        if (warm)
        {
            selected.Resources.Pause = true;
            ChefLoading.WarmDefault(selected);
            ChefLoading.Update();
            Check(selected.Resources.Starts == 1 && selected.Resources.Model == null, "warmup in progress");
            selected.Resources.Completed = true;
        }
        var data = Pick(selected);
        view.SetChefData(data, force);
        Check(view.Applied.Count == 1 && view.Applied[0] == "ArcticFox", "first assignment must be DIY");
        Check(view.GetComponent<ChefMeshReplacer>().Data == data, "preserve selected chef and colour");
        Drain();
        Check(view.Applied.Count == 1, "no queued reapply");
        Check(selected.Resources.Starts == 1, "duplicate import");

        var cached = View(true);
        cached.SetChefData(data, false);
        Check(cached.Applied[0] == "ArcticFox" && selected.Resources.Starts == 1, "ready local model");

        var next = new DIYChefAvatarData { HeadName = "Fox" };
        view.SetChefData(Pick(next), true);
        Check(view.Applied.Count == 1 && next.Resources.Starts == 0, "subsequent change keeps previous model");
        Drain();
        Check(view.Applied.Count == 2 && view.Applied[1] == "Fox", "asynchronous change completes");
    }

    static void PreloadedModels()
    {
        var chefs = new DIYChefAvatarData[9];
        for (int i = 0; i < chefs.Length; i++)
        {
            var chef = chefs[i] = new DIYChefAvatarData { HeadName = "Lobby" + i };
            chef.Resources.Source.Hash = "source";
            chef.Resources.Source.PackageHash = "ready";
            ResourceCache.All.Add(chef.Resources);
        }
        ChefUiCache.Schedule(chefs);
        for (int i = 0; i < chefs.Length; i++) ChefUiCache.Tick(true);
        chefs[0].Resources.Bytes = (int)ChefUiCache.Budget;
        chefs[0].Resources.References = 1;
        Drain();
        Check(chefs[0].Resources.Starts == 0, "respect UI byte budget");
        chefs[0].Resources.References = 0;
        foreach (var chef in chefs) chef.Resources.Bytes = 0;
        chefs[0].Resources.Fail = true;
        for (int i = 0; i < 12; i++) ChefLoading.Update();
        foreach (var chef in chefs) chef.Resources.Bytes = 1024;
        Drain();
        Check(!chefs[0].Resources.ImportFailed, "speculative failure does not poison normal import");
        var card = View(true);
        card.gameObject.AddComponent<UIPlayerMenuBehaviour>();
        card.GetComponent<ChefMeshReplacer>().m_modelType = ChefMeshReplacer.ChefModelType.UI;
        for (int i = 1; i < chefs.Length; i++)
        {
            card.SetChefData(Pick(chefs[i]), false);
            Check(card.Applied.Count == i && card.Applied[i - 1] == chefs[i].HeadName &&
                chefs[i].Resources.Starts == 1, "warm switch applies immediately without another import");
        }
        chefs[1].Resources.References = 1;
        ProcessMemory.Available = 490;
        ChefUiCache.Tick(true);
        Drain();
        Check(!ChefUiCache.CanPrepare && chefs[2].Resources.Model != null, "short dip preserves prepared models");
        ProcessMemory.Available = 300;
        ChefUiCache.Tick(true);
        Drain();
        Check(!ChefUiCache.Enabled && chefs[1].Resources.Model != null && chefs[2].Resources.Model == null,
            "memory pressure restores normal cache and preserves pinned model");
        ProcessMemory.Available = 800;
        ChefUiCache.Tick(true);
        Check(!ChefUiCache.Enabled, "no eviction and rebuild loop");
        Time.realtimeSinceStartup += 5;
        ChefUiCache.Tick(true);
        Drain();
        Check(ChefUiCache.Enabled && chefs[2].Resources.Model != null && chefs[1].Resources.Starts == 1,
            "recover UI preloads after transient pressure without rebuilding retained models");
        ChefUiCache.Reset();
        ResourceCache.All.Clear();
    }

    static void Main()
    {
        BindingRegression.Run();
        const int mib = 1024 * 1024;
        var large = new DIYChefAvatarData();
        var unused = new DIYChefAvatarData();
        var other = new DIYChefAvatarData();
        ChefUiCache.Schedule(new[] { large, unused, other });
        ResourceCache.All.AddRange(new[] { large.Resources, unused.Resources, other.Resources });
        large.Resources.Bytes = 102882776;
        large.Resources.LastUsed = 10;
        other.Resources.Bytes = 90 * mib;
        other.Resources.LastUsed = 20;
        Drain();
        Check(large.Resources.Bytes != 0 && other.Resources.Bytes != 0,
            "FrontEnd and game resources share the local budget before UI creation");
        unused.Resources.Bytes = 330 * mib;
        unused.Resources.LastUsed = -1;
        Drain();
        Check(unused.Resources.Bytes == 0 && large.Resources.Bytes != 0, "discard unused preloads before active choices");
        other.Resources.Bytes = 420 * mib;
        Drain();
        Check(large.Resources.Bytes == 0 && other.Resources.Bytes != 0, "evict least recently used when combined budget fills");
        ChefUiCache.Reset();
        ResourceCache.All.Clear();
        PreloadedModels();
        var a = new DIYChefAvatarData();
        var b = new DIYChefAvatarData();
        b.Resources.Source.Hash = "b";
        ChefUiCache.Schedule(new[] { a, b });
        ChefUiCache.Tick(true);
        Check(ImportWorker.Last == null, "wait for source hash");
        a.Resources.Source.Hash = "a";
        ChefUiCache.Tick(false);
        Check(ImportWorker.Last == null, "foreground work takes priority");
        ChefUiCache.Tick(true);
        var first = ImportWorker.Last;
        ChefUiCache.Schedule(new[] { b });
        ChefUiCache.Tick(true);
        Check(first.Cancelled && first == ImportWorker.Last, "refresh cancels and drains old worker");
        first.Finish();
        ChefUiCache.Tick(true);
        ImportWorker.Last.Finish();
        ChefUiCache.Tick(true);
        Check(a.Resources.Source.PackageHash == null && b.Resources.Source.PackageHash == "prepared",
            "prepare only the new selection without instantiating a model");
        a.Resources.Source.Error = "invalid";
        ChefUiCache.Schedule(new[] { a });
        ChefUiCache.Tick(true);
        Check(ImportWorker.Last.Completed, "skip invalid entry");
        ChefUiCache.Reset();
        // Original startup order: a different preference was queued before the roll.
        var lobby = View(true);
        var rolled = new DIYChefAvatarData { HeadName = "ArcticFox" };
        ChefLoading.WarmDefault(new DIYChefAvatarData { HeadName = "Fox" });
        ChefLoading.WarmDefault(rolled);
        lobby.SetChefData(Pick(rolled), true);
        Check(lobby.Applied.Count == 1 && lobby.Applied[0] == "ArcticFox", "first visible assignment");
        Drain();
        Check(lobby.Applied.Count == 1 && rolled.Resources.Starts == 1, "no delayed replacement");

        FirstLocal(false, true);
        FirstLocal(true, false);

        var failed = new DIYChefAvatarData { HeadName = "Broken" };
        failed.Resources.Fail = true;
        var local = View(true);
        local.SetChefData(Pick(failed), true);
        Drain();
        Check(local.Applied.Count == 1 && local.Applied[0] == "Official" && failed.Resources.Starts == 1,
            "failed import falls back once");

        var remote = View(false);
        var peer = new DIYChefAvatarData { HeadName = "Peer" };
        remote.SetChefData(Pick(peer), false);
        Check(remote.Applied[0] == "Official" && peer.Resources.Starts == 0, "remote player does not block");
        Drain();
        Check(remote.Applied.Count == 2 && remote.Applied[1] == "Peer", "remote model eventually applied");

        var menu = View(true);
        menu.gameObject.AddComponent<UIPlayerMenuBehaviour>();
        var card = new DIYChefAvatarData { HeadName = "Card" };
        menu.SetChefData(Pick(card), true);
        Check(menu.Applied[0] == "Official" && card.Resources.Starts == 0, "player menu remains asynchronous");
        Drain();
        Check(menu.Applied.Count == 2 && menu.Applied[1] == "Card", "player menu update completes");

        var nextCard = new DIYChefAvatarData { HeadName = "Next" };
        nextCard.template.HeadName = "Male Asian";
        menu.SetChefData(Pick(nextCard), false);
        Check(menu.Applied.Count == 2 && nextCard.Resources.Starts == 0,
            "player menu must keep Card while loading, got " + string.Join(", ", menu.Applied.ToArray()));
        Drain();
        Check(menu.Applied.Count == 3 && menu.Applied[2] == "Next", "direct transition to next DIY chef");

        menu.GetComponent<ChefMeshReplacer>().m_modelType = ChefMeshReplacer.ChefModelType.UI;
        var skipped = new DIYChefAvatarData { HeadName = "Skipped" };
        menu.SetChefData(Pick(skipped), true);
        menu.SetChefData(Pick(new ChefAvatarData { HeadName = "Stock" }), true);
        Drain();
        Check(menu.Applied.Count == 4 && menu.Applied[3] == "Stock" && skipped.Resources.Starts == 0,
            "rapid UI card changes skip both the template and the cancelled chef");

        var grid = View(true);
        grid.gameObject.AddComponent<ChefGridPortraitActor>();
        var portrait = new DIYChefAvatarData { HeadName = "Preview" };
        grid.SetChefData(Pick(portrait), true);
        Check(grid.Applied.Count == 0 && portrait.Resources.Starts == 0, "grid remains asynchronous");
        grid.SetChefData(Pick(new ChefAvatarData()), false);
        Drain();
        Check(grid.Applied.Count == 1 && grid.Applied[0] == "Official", "stock choice cancels pending preview");
        Console.WriteLine("PASS: first local DIY model, warmup, cached model, changes, failure, remote and preview");
    }
}
