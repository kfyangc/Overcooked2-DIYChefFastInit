using System;
using BepInEx.Configuration;
using BitStream;
using OC2DIYChef;
using Team17.Online;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;

static class PlayerHatRegression
{
    static int checks;
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
    static PlayerHatMessage Roundtrip(PlayerHatMessage packet)
    {
        var writer = new BitStreamWriter(); packet.Serialise(writer);
        var copy = new PlayerHatMessage();
        Check(copy.Deserialise(new BitStreamReader(writer)), "packet deserialises");
        return copy;
    }
    static User Local(EngagementSlot slot, User.SplitStatus split = User.SplitStatus.Whole)
    { return new User { IsLocal = true, Machine = User.MachineID.One, Engagement = slot, Split = split }; }
    static GameObject Actor(User user)
    {
        var actor = new GameObject(); actor.AddComponent<ChefMeshReplacer>(); actor.AddComponent<HatMeshVisibility>();
        PlayerHats.Bind(actor, user); return actor;
    }
    static void Main()
    {
        var config = new ConfigFile(); PlayerHats.Configure(config);
        int chefChanges = 0; ClientUserSystem.usersChanged = () => chefChanges++;
        var p1 = Local(EngagementSlot.One); var p2 = Local(EngagementSlot.Two);
        var split = Local(EngagementSlot.One, User.SplitStatus.SplitPadGuest);
        var first = Actor(p1); var second = Actor(p2); var guest = Actor(split);
        Check(PlayerHats.Resolve(first, "Chef_Fox") == "Fancy", "initial selection inherits prefer.txt");
        PlayerHats.Set(p1, "None"); PlayerHats.Set(p2, "Santa"); PlayerHats.Set(split, "Baseballcap");
        Check(PlayerHats.Resolve(first, "Chef_Fox") == "None" && PlayerHats.Resolve(second, "Chef_Fox") == "Santa" &&
            PlayerHats.Resolve(guest, "Chef_Fox") == "Baseballcap", "same chef has separate hats for each local and split player");
        Check(chefChanges == 0, "hat changes do not emit avatar events or reset unrelated player input");
        PlayerHats.Update(); int applied = HatData.Applied;
        PlayerHats.Update(); Check(HatData.Applied == applied, "unchanged actors do not continually reapply hats");
        first.GetComponent<ChefMeshReplacer>().ChefModel = new GameObject(); PlayerHats.Update();
        Check(HatData.Applied == applied + 1, "replaced player model reacquires the chosen hat");
        var transaction = new PlayerHatTransaction(); transaction.Begin(); transaction.Capture(p1); transaction.Capture(p2);
        PlayerHats.Set(p1, "Fancy"); transaction.Capture(p1); PlayerHats.Set(p2, "None"); transaction.Dispose();
        Check(PlayerHats.Get(p1) == "None" && PlayerHats.Get(p2) == "Santa", "cancel restores each player's initial hat despite repeated refresh capture");
        transaction.Begin(); transaction.Capture(p1); PlayerHats.Set(p1, "Fancy"); transaction.Commit(); transaction.Dispose();
        Check(PlayerHats.Get(p1) == "Fancy", "confirmation preserves the edited hat");
        var custom = new HatData { HatName = "Hat_巫师帽" }; DIYChefCustomisation.diyHats.Add(custom);
        PlayerHats.Set(p1, "Baseballcap"); PlayerHats.Cycle(p1, 1);
        Check(PlayerHats.Get(p1) == "巫师帽", "cycling offers installed DIY hats independently of prefer.txt assignments");
        PlayerHats.Cycle(p1, 1);
        Check(PlayerHats.Get(p1) == PlayerHats.Inherit, "cycling wraps from the last installed hat to the default");
        PlayerHats.Cycle(p1, -1);
        Check(PlayerHats.Get(p1) == "巫师帽" && PlayerHats.Get(p2) == "Santa", "cycling backward wraps and preserves the other player's choice");
        PlayerHats.Update();
        Check(ChefLoading.Requests > 0, "unprepared DIY hats enter deferred resource loading");
        custom.prefab = new GameObject(); PlayerHats.Update();
        Check(first.GetComponent<PlayerHatOwner>().AppliedHat == "巫师帽", "loaded hat attaches after asynchronous completion");
        var thumbnail = Actor(p1); PlayerHats.Bind(thumbnail, p1, true);
        Check(PlayerHats.Resolve(thumbnail, "Chef_Fox") == "Fancy", "shared thumbnail actor keeps author defaults rather than a player's override");
        PlayerHats.BindThumbnail(thumbnail);
        Check(PlayerHats.Resolve(thumbnail, "Chef_Fox") == "Fancy" && PlayerHats.Resolve(thumbnail, "Chef_Other") == "",
            "thumbnail actor uses prefer.txt hats and the native fallback for unconfigured chefs");
        PlayerHats.Set(p1, "Santa");
        Check(PlayerHats.Resolve(thumbnail, "Chef_Fox") == "Fancy", "switching a player's hat cannot affect thumbnail rendering or its resource request");
        var previousDefaults = DIYChefCustomisation.preferredChefs;
        DIYChefCustomisation.preferredChefs = new[] { new System.Collections.Generic.KeyValuePair<string, string>("Chef_Fox", "Santa") };
        Check(PlayerHats.Resolve(thumbnail, "Chef_Fox") == "Santa", "a live prefer.txt default hat edit reaches the thumbnail actor");
        DIYChefCustomisation.preferredChefs = previousDefaults;
        PlayerHats.Set(p1, "巫师帽");
        PlayerHats.Shutdown(); PlayerHats.Configure(config);
        Check(PlayerHats.Get(Local(EngagementSlot.One)) == "巫师帽" && PlayerHats.Get(Local(EngagementSlot.Two)) == "Santa",
            "input-slot preferences survive service recreation and new User instances");
        var remote = new User { Machine = User.MachineID.Two, Engagement = EngagementSlot.One };
        var remoteActor = Actor(remote);
        PlayerHats.Receive(remote, "PeerOnlyHat", "", "");
        Check(PlayerHats.Get(remote) == "PeerOnlyHat" && PlayerHats.Resolve(remoteActor, "Chef_Fox") == "",
            "an unavailable slot override is preserved for forwarding and renders the game default state");
        DIYChefCustomisation.localClient = new Client();
        DIYChefCustomisation.localServer = new Server();
        var identity = new ChefAvatarMessage();
        identity.Initialise(127, User.MachineID.Two, EngagementSlot.One, User.SplitStatus.Whole);
        var legacy = Roundtrip(new PlayerHatMessage { Users = new[] { identity }, Hats = new[] { "Baseballcap" } });
        Check(legacy.Hats[0] == "Baseballcap" && PlayerHats.Get(remote) == "PeerOnlyHat",
            "decoding a legacy packet does not change remote state");
        var invalid = new BitStreamWriter(); invalid.Write(false); invalid.Write(7, 3);
        Check(!new PlayerHatMessage().Deserialise(new BitStreamReader(invalid)), "invalid roster size is rejected");
        PlayerHats.Remove(remote); Check(PlayerHats.Get(remote) == PlayerHats.Inherit, "departing remote identity releases its old hat");
        // --- default-chef fallback and peer hat resolutions ---
        ClientUserSystem.m_Users._items = new[] { p1, remote };
        var defaultActor = Actor(remote);
        DIYChefCustomisation.userDIYChefID[1] = 7; // a DIY chef this machine does not have
        PlayerHats.Bind(defaultActor, remote);
        PlayerHats.Receive(remote, "None", "", "Santa");
        Check(defaultActor.GetComponent<PlayerHatOwner>().DefaultFallback &&
            PlayerHats.Resolve(defaultActor, "Chef_Snowman") == "Santa",
            "a missing peer chef renders the peer's default chef wearing the peer's default hat, ignoring the slot override");
        PlayerHats.Receive(remote, "None", "", "PeerOnlyHat");
        Check(PlayerHats.Resolve(defaultActor, "Chef_Snowman") == "",
            "a peer default hat missing locally shows the game default instead of the viewer's prefer.txt");
        DIYChefCustomisation.userDIYChefID[1] = -1;
        PlayerHats.Bind(defaultActor, remote);
        PlayerHats.Receive(remote, "@default", "Santa", "");
        Check(PlayerHats.Resolve(defaultActor, "Chef_Fox") == "Santa",
            "an unset slot renders the peer's current-chef resolution rather than the viewer's prefer.txt");
        PlayerHats.Receive(remote, "@default", "PeerOnlyHat", "");
        Check(PlayerHats.Resolve(defaultActor, "Chef_Fox") == "",
            "a peer current-chef hat missing locally shows the game default as well");
        PlayerHats.Receive(remote, "Baseballcap", "Santa", "");
        Check(PlayerHats.Resolve(defaultActor, "Chef_Fox") == "Baseballcap",
            "an explicit slot override still wins for a chef both machines own");
        PlayerHats.Remove(remote);
        Check(PlayerHats.Resolve(defaultActor, "Chef_Fox") == "",
            "without a compatible declaration remote players keep their native hats");
        var localFallback = Actor(p1);
        DIYChefCustomisation.userDIYChefID[0] = 7;
        PlayerHats.Bind(localFallback, p1);
        DIYChefCustomisation.preferredChefs = new[] {
            new System.Collections.Generic.KeyValuePair<string, string>("Chef_Snowman", "Santa") };
        Check(PlayerHats.Resolve(localFallback, "Chef_Snowman") == "Santa",
            "a locally missing selected chef falls back to the viewer's own default-chef preference, not the slot override");
        DIYChefCustomisation.userDIYChefID[0] = -1;
        PlayerHats.Bind(localFallback, p1);
        DIYChefCustomisation.preferredChefs = new[] {
            new System.Collections.Generic.KeyValuePair<string, string>("Chef_Fox", "Fancy"),
            new System.Collections.Generic.KeyValuePair<string, string>("Chef_Snowman", "Santa") };
        DIYChefCustomisation.defaultChefHead = "Chef_Snowman";
        p1.SelectedChefData = new GameSession.SelectedChefData { Character = new ChefAvatarData { HeadName = "Chef_Fox" } };
        var reported = PlayerHats.Compose(p1);
        Check(reported.Slot == "巫师帽" && reported.Chef == "Fancy" && reported.Default == "Santa",
            "local report carries override and both resolved defaults");
        string hash = Convert.ToBase64String(new byte[32]);
        custom.Resources.Source = new AppearanceSource { Hash = hash };
        remote.PlatformID = new Platform { m_steamId = new Steamworks.CSteamID(20) };
        var snapshot = new AppearanceSnapshot { Session = 1, Revision = 1 };
        snapshot.Slots.Add(new AppearanceSlot { Machine = (byte)remote.Machine, Engagement = (byte)remote.Engagement,
            Split = (byte)remote.Split, Official = 1, Chef = hash, SlotHat = hash, ChefHat = "None", DefaultHat = "Santa" });
        var room = new SteamOnlineMultiplayerSessionTransportCoordinator();
        PackageStore.Enabled = true;
        SteamAppearance.Opened(room, new Steamworks.CSteamID(100), true);
        var members = Steamworks.SteamMatchmaking.Values;
        members[30] = snapshot.Encode();
        SteamAppearance.Tick();
        Check(DIYChefCustomisation.userDIYChefID[1] == -1, "another Steam member cannot claim a slot");
        var publication = members[10];
        members[20] = snapshot.Encode();
        ChefSelectionMenu.Editing = true;
        PlayerHats.Set(p1, "Santa");
        Time.realtimeSinceStartup++;
        SteamAppearance.Tick();
        Check(publication == members[10] && DIYChefCustomisation.userDIYChefID[1] == ChefIdentity.Missing,
            "preview stays private while receiving a missing peer appearance");
        PlayerHats.Bind(defaultActor, remote);
        Check(PlayerHats.Resolve(defaultActor, "Chef_Snowman") == "Santa", "sender fallback hat");
        RoomPackages.Ready = 501;
        Time.realtimeSinceStartup++;
        SteamAppearance.Tick();
        Check(DIYChefCustomisation.userDIYChefID[1] == 501, "ready package refreshes without reselection");
        var installed = new DIYChefAvatarData { LocalID = 300, HeadName = "Renamed" };
        installed.Resources.Source = new AppearanceSource { Hash = hash };
        DIYChefCustomisation.diyChefs.Add(installed);
        DIYChefCustomisation.Catalog.Installed.Add("disabled", installed);
        ChefSelectionMenu.Editing = false;
        Time.realtimeSinceStartup++;
        SteamAppearance.Tick();
        PlayerHats.Bind(defaultActor, remote);
        Check(DIYChefCustomisation.userDIYChefID[1] == 300 && PlayerHats.Resolve(defaultActor, "Renamed") == "巫师帽",
            "verified disabled resource and renamed custom hat resolve without matching IDs");
        Time.realtimeSinceStartup++;
        SteamAppearance.Tick();
        Check(AppearanceSnapshot.Decode(members[10]).Slots[0].SlotHat == "Santa", "publish after confirmation");
        var splitPeer = new User { Machine = remote.Machine, Engagement = remote.Engagement,
            Split = User.SplitStatus.SplitPadGuest };
        ClientUserSystem.m_Users._items = new[] { p1, remote, splitPeer };
        snapshot.Slots.Add(new AppearanceSlot { Machine = (byte)remote.Machine, Engagement = (byte)remote.Engagement,
            Split = (byte)splitPeer.Split, Official = 1, Chef = hash, SlotHat = "Santa", ChefHat = "", DefaultHat = "" });
        snapshot.Revision++;
        members[20] = snapshot.Encode();
        Time.realtimeSinceStartup++;
        SteamAppearance.Tick();
        Check(DIYChefCustomisation.userDIYChefID[2] == 300 && PlayerHats.Get(splitPeer) == "Santa",
            "guest without a Steam ID resolves through an unambiguous machine owner");
        members[20] = "";
        Time.realtimeSinceStartup++;
        SteamAppearance.Tick();
        Check(DIYChefCustomisation.userDIYChefID[1] == -1 && PlayerHats.Get(remote) == PlayerHats.Inherit,
            "absent declaration returns to official identity");
        members[20] = snapshot.Encode();
        Time.realtimeSinceStartup++;
        SteamAppearance.Tick();
        Steamworks.SteamMatchmaking.Members = new ulong[0];
        Time.realtimeSinceStartup++;
        SteamAppearance.Tick();
        Check(DIYChefCustomisation.userDIYChefID[1] == -1 && DIYChefCustomisation.userDIYChefID[2] == -1,
            "lobby membership loss drops peer state before transport shutdown");
        SteamAppearance.End();
        DIYChefCustomisation.diyHats.Add(new HatData { HatName = "Hat_Online", Downloaded = true });
        PlayerHats.Set(p1, "巫师帽");
        PlayerHats.Cycle(p1, 1);
        Check(PlayerHats.Get(p1) == PlayerHats.Inherit, "downloaded hats stay out of personal choices");
        Check(DIYChefCustomisation.localClient.Last == null && DIYChefCustomisation.localServer.Last == null,
            "no legacy hat reports or snapshots sent");

        installed.DirectoryKey = "MyPrivateChef";
        custom.sourceName = "巫师帽";
        string hatHash = Convert.ToBase64String(new byte[32]);
        custom.Resources.Source = new AppearanceSource { Hash = hatHash };
        SteamAppearance.ShareAppearances = true;
        SteamAppearance.ShareConsentConfirmed = false;
        Check(!SteamAppearance.CanShareSource(hash, false) && !SteamAppearance.CanShareSource(hatHash, true),
            "unconfirmed first-run consent blocks all uploads even when ShareAppearances is true");
        SteamAppearance.ShareConsentConfirmed = true;
        DIYChefCustomisation.PrivateChefs.Clear();
        DIYChefCustomisation.PrivateHats.Clear();
        Check(SteamAppearance.CanShareSource(hash, false) && SteamAppearance.CanShareSource(hatHash, true),
            "public chef and hat are shareable when global sharing is enabled");
        DIYChefCustomisation.PrivateChefs.Add("MyPrivateChef");
        Check(!SteamAppearance.CanShareSource(hash, false) && SteamAppearance.CanShareSource(hatHash, true),
            "private chef blocks chef package sharing without affecting public hats");
        DIYChefCustomisation.PrivateHats.Add("巫师帽");
        Check(!SteamAppearance.CanShareSource(hatHash, true),
            "private hat blocks hat package sharing");
        DIYChefCustomisation.PrivateChefs.Clear();
        DIYChefCustomisation.PrivateHats.Clear();
        SteamAppearance.ShareAppearances = false;
        Check(!SteamAppearance.CanShareSource(hash, false) && !SteamAppearance.CanShareSource(hatHash, true),
            "disabling global ShareAppearances blocks both chefs and hats");
        SteamAppearance.ShareAppearances = true;
        Console.WriteLine("PASS: " + checks + " player-hat persistence, transaction, resource and network checks.");
    }
}
