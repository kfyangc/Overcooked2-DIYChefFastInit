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

    static void Main()
    {
        var a = new DIYChefAvatarData();
        var b = new DIYChefAvatarData();
        b.Resources.Source.Hash = "b";
        LobbyChefCache.Schedule(new[] { a, b });
        LobbyChefCache.Tick(true);
        Check(ImportWorker.Last == null, "wait for source hash");
        a.Resources.Source.Hash = "a";
        LobbyChefCache.Tick(false);
        Check(ImportWorker.Last == null, "foreground work takes priority");
        LobbyChefCache.Tick(true);
        var first = ImportWorker.Last;
        LobbyChefCache.Schedule(new[] { b });
        LobbyChefCache.Tick(true);
        Check(first.Cancelled && first == ImportWorker.Last, "refresh cancels and drains old worker");
        first.Finish();
        LobbyChefCache.Tick(true);
        ImportWorker.Last.Finish();
        LobbyChefCache.Tick(true);
        Check(a.Resources.Source.PackageHash == null && b.Resources.Source.PackageHash == "prepared",
            "prepare only the new selection without instantiating a model");
        a.Resources.Source.Error = "invalid";
        LobbyChefCache.Schedule(new[] { a });
        LobbyChefCache.Tick(true);
        Check(ImportWorker.Last.Completed, "skip invalid entry");
        LobbyChefCache.Reset();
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
