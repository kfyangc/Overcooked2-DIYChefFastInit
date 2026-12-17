using System;
using System.Reflection;
using OC2DIYChef;
using Team17.Online;
using UnityEngine;

static class LiveChefAppearanceRegression
{
    static readonly MethodInfo LateUpdateMethod =
        typeof(LiveChefAppearance).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

    static int Main()
    {
        TestBeforeStartEntitiesThenStartEntities();
        TestMissingBackpackAttachPoint();
        TestDeferredWhileCarryingItemThenAppliedWhenEmpty();
        TestUnusedTemplateBoneDoesNotBreakOverlay();
        TestWeightedMissingBoneStillRejectsCleanly();
        TestInitialAppliedDoesNotDuplicateOverlay();
        Console.WriteLine("PASS LiveChefAppearanceRegression");
        return 0;
    }

    static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception("ASSERTION FAILED: " + message);
    }

    static void ResetGlobals()
    {
        Time.realtimeSinceStartup = 1f;
        DIYChefCustomisation.diyChefs.Clear();
        DIYChefCustomisation.userDIYChefID = new[] { -1, -1, -1, -1 };
        DIYChefPlugin.Warnings.Clear();
        ChefLoading.WarmGameCalls = 0;
        PlayerHats.BindCalls = 0;
        Patch.AssignBodyColourCalls = 0;
    }

    static GameObject BuildChefModel(string headName, bool includeTailBone, bool tailHasWeight)
    {
        var root = new GameObject("Chef");
        var anim = root.AddComponent<Animator>();
        anim.isInitialized = true;

        var skeleton = new GameObject("Skeleton");
        skeleton.transform.SetParent(root.transform, false);
        var bodyJoint = new GameObject("Jnt_Body");
        bodyJoint.transform.SetParent(skeleton.transform, false);
        var headJoint = new GameObject("Head");
        headJoint.transform.SetParent(bodyJoint.transform, false);
        Transform tailJoint = null;
        if (includeTailBone)
        {
            var tailObj = new GameObject("Jnt_Tail");
            tailObj.transform.SetParent(bodyJoint.transform, false);
            tailJoint = tailObj.transform;
        }

        var meshRoot = new GameObject("Mesh");
        meshRoot.transform.SetParent(root.transform, false);

        var body = new GameObject("Body");
        body.transform.SetParent(meshRoot.transform, false);
        var bodySmr = body.AddComponent<SkinnedMeshRenderer>();
        bodySmr.rootBone = bodyJoint.transform;
        bodySmr.bones = includeTailBone
            ? new[] { bodyJoint.transform, tailJoint }
            : new[] { bodyJoint.transform };
        bodySmr.sharedMesh = new Mesh
        {
            boneWeights = new[]
            {
                new BoneWeight
                {
                    boneIndex0 = 0, weight0 = 1f,
                    boneIndex1 = includeTailBone ? 1 : 0, weight1 = tailHasWeight ? 0.5f : 0f
                }
            }
        };

        var head = new GameObject(headName);
        head.transform.SetParent(meshRoot.transform, false);
        head.SetActive(false);
        var headSmr = head.AddComponent<SkinnedMeshRenderer>();
        headSmr.rootBone = headJoint.transform;
        headSmr.bones = new[] { headJoint.transform };
        headSmr.sharedMesh = new Mesh
        {
            boneWeights = new[] { new BoneWeight { boneIndex0 = 0, weight0 = 1f } }
        };

        return root;
    }

    static void SetupRemoteChef(out GameObject actor, out PlayerAttachmentCarrier carrier, out LiveChefAppearance live,
        bool targetHasTail = true, bool diyHasTail = true, bool tailHasWeight = false)
    {
        ResetGlobals();
        var user = new User { IsLocal = false, EntityID = 42 };
        ClientUserSystem.m_Users = new UserList { _items = new[] { user } };

        var diy = new DIYChefAvatarData
        {
            LocalID = 0,
            HeadName = "Chef_CustomFox",
            InGamePrefab = BuildChefModel("Chef_CustomFox", diyHasTail, tailHasWeight)
        };
        diy.Resources.Chef = diy;
        DIYChefCustomisation.diyChefs.Add(diy);
        DIYChefCustomisation.userDIYChefID[0] = 0;

        actor = new GameObject("RemoteChefActor");
        var replacer = actor.AddComponent<ChefMeshReplacer>();
        replacer.ChefModel = BuildChefModel("Chef_Default", targetHasTail, false);
        replacer.Data = new GameSession.SelectedChefData(new ChefAvatarData { HeadName = "Chef_Default" }, new ChefColourData());

        carrier = actor.AddComponent<PlayerAttachmentCarrier>();
        var clientCarrier = actor.AddComponent<ClientPlayerAttachmentCarrier>();
        clientCarrier.AttachmentCarrier = carrier;

        LiveChefAppearance.Bind(actor, user, 42);
        live = actor.GetComponent<LiveChefAppearance>();
    }

    static void Tick(LiveChefAppearance live)
    {
        LateUpdateMethod.Invoke(live, null);
    }

    // Reproduces the exact multiplayer bug: AssignChefsToUsers runs before GameState.StartEntities
    // initializes PlayerAttachmentCarrier.m_attachPoints.
    static void TestBeforeStartEntitiesThenStartEntities()
    {
        GameObject actor;
        PlayerAttachmentCarrier carrier;
        LiveChefAppearance live;
        SetupRemoteChef(out actor, out carrier, out live);

        // Frame 1: immediately after ReplaceMesh (before StartEntities). Attach points are null.
        Tick(live);
        Assert(DIYChefPlugin.Warnings.Count == 0,
            "Before StartEntities must defer cleanly without warning/failure, got: " + string.Join("; ", DIYChefPlugin.Warnings.ToArray()));

        // Simulate GameState.StartEntities initializing Attachment & Attachment_Backpack.
        var attachDefault = new GameObject("Attachment");
        var attachBack = new GameObject("Attachment_Backpack");
        carrier.SetAttachPoint(PlayerAttachTarget.Default, attachDefault.transform);
        carrier.SetAttachPoint(PlayerAttachTarget.Back, attachBack.transform);

        Time.realtimeSinceStartup += 0.25f;
        Tick(live);

        var overlay = actor.GetComponent<ChefMeshReplacer>().ChefModel.transform.Find("DIYChefAppearance");
        Assert(overlay != null && overlay.gameObject.activeSelf,
            "After StartEntities initializes attach points, remote DIY chef overlay must appear");
        Assert(DIYChefPlugin.Warnings.Count == 0, "Expected zero warnings after StartEntities");
    }

    static void TestMissingBackpackAttachPoint()
    {
        GameObject actor;
        PlayerAttachmentCarrier carrier;
        LiveChefAppearance live;
        SetupRemoteChef(out actor, out carrier, out live);

        var attachDefault = new GameObject("Attachment");
        carrier.SetAttachPoint(PlayerAttachTarget.Default, attachDefault.transform);
        // Back attach point intentionally left null.

        Tick(live);
        var overlay = actor.GetComponent<ChefMeshReplacer>().ChefModel.transform.Find("DIYChefAppearance");
        Assert(overlay != null && overlay.gameObject.activeSelf,
            "Missing Attachment_Backpack must not block or fail remote DIY chef overlay");
        Assert(DIYChefPlugin.Warnings.Count == 0, "Expected zero warnings when Attachment_Backpack is null");
    }

    static void TestDeferredWhileCarryingItemThenAppliedWhenEmpty()
    {
        GameObject actor;
        PlayerAttachmentCarrier carrier;
        LiveChefAppearance live;
        SetupRemoteChef(out actor, out carrier, out live);

        var attachDefault = new GameObject("Attachment");
        var heldPlate = new GameObject("Plate");
        heldPlate.transform.SetParent(attachDefault.transform, false);
        var attachBack = new GameObject("Attachment_Backpack");
        carrier.SetAttachPoint(PlayerAttachTarget.Default, attachDefault.transform);
        carrier.SetAttachPoint(PlayerAttachTarget.Back, attachBack.transform);

        Tick(live);
        Assert(actor.GetComponent<ChefMeshReplacer>().ChefModel.transform.Find("DIYChefAppearance") == null,
            "Must defer overlay while chef is carrying an item");

        heldPlate.transform.SetParent(null, false);
        Time.realtimeSinceStartup += 0.25f;
        Tick(live);

        var overlay = actor.GetComponent<ChefMeshReplacer>().ChefModel.transform.Find("DIYChefAppearance");
        Assert(overlay != null && overlay.gameObject.activeSelf,
            "Must apply remote DIY chef overlay once carried item is released");
    }

    static void TestUnusedTemplateBoneDoesNotBreakOverlay()
    {
        GameObject actor;
        PlayerAttachmentCarrier carrier;
        LiveChefAppearance live;
        // Native default chef has no Jnt_Tail, DIY chef template has an unused (0-weight) Jnt_Tail.
        SetupRemoteChef(out actor, out carrier, out live, targetHasTail: false, diyHasTail: true, tailHasWeight: false);

        var attachDefault = new GameObject("Attachment");
        var attachBack = new GameObject("Attachment_Backpack");
        carrier.SetAttachPoint(PlayerAttachTarget.Default, attachDefault.transform);
        carrier.SetAttachPoint(PlayerAttachTarget.Back, attachBack.transform);

        Tick(live);
        var overlay = actor.GetComponent<ChefMeshReplacer>().ChefModel.transform.Find("DIYChefAppearance");
        Assert(overlay != null && overlay.gameObject.activeSelf,
            "Zero-weight template bone missing on native skeleton must not break overlay");
    }

    static void TestWeightedMissingBoneStillRejectsCleanly()
    {
        GameObject actor;
        PlayerAttachmentCarrier carrier;
        LiveChefAppearance live;
        // Native skeleton lacks Jnt_Tail, and DIY mesh actually weights vertices to Jnt_Tail.
        SetupRemoteChef(out actor, out carrier, out live, targetHasTail: false, diyHasTail: true, tailHasWeight: true);

        var attachDefault = new GameObject("Attachment");
        var attachBack = new GameObject("Attachment_Backpack");
        carrier.SetAttachPoint(PlayerAttachTarget.Default, attachDefault.transform);
        carrier.SetAttachPoint(PlayerAttachTarget.Back, attachBack.transform);

        Tick(live);
        var overlay = actor.GetComponent<ChefMeshReplacer>().ChefModel.transform.Find("DIYChefAppearance");
        Assert(overlay == null, "Weighted missing bone must keep original model instead of stretching mesh");
        Assert(DIYChefPlugin.Warnings.Count == 1 && DIYChefPlugin.Warnings[0].Contains("Missing bone Jnt_Tail"),
            "Expected Missing bone Jnt_Tail warning");
    }

    static void TestInitialAppliedDoesNotDuplicateOverlay()
    {
        ResetGlobals();
        var user = new User { IsLocal = false, EntityID = 42 };
        ClientUserSystem.m_Users = new UserList { _items = new[] { user } };

        var diy = new DIYChefAvatarData
        {
            LocalID = 0,
            HeadName = "Chef_CustomFox",
            InGamePrefab = BuildChefModel("Chef_CustomFox", true, false)
        };
        diy.Resources.Chef = diy;
        DIYChefCustomisation.diyChefs.Add(diy);
        DIYChefCustomisation.userDIYChefID[0] = 0;

        var actor = new GameObject("RemoteChefActor");
        var replacer = actor.AddComponent<ChefMeshReplacer>();
        replacer.ChefModel = BuildChefModel("Chef_CustomFox", true, false);
        replacer.Data = new GameSession.SelectedChefData(diy, new ChefColourData());

        var carrier = actor.AddComponent<PlayerAttachmentCarrier>();
        var attachDefault = new GameObject("Attachment");
        carrier.SetAttachPoint(PlayerAttachTarget.Default, attachDefault.transform);

        LiveChefAppearance.Bind(actor, user, 42, initialApplied: 0);
        var live = actor.GetComponent<LiveChefAppearance>();

        Tick(live);
        Time.realtimeSinceStartup += 0.25f;
        Tick(live);

        Assert(replacer.ChefModel.transform.Find("DIYChefAppearance") == null,
            "Native in-game DIY chef already applied in ReplaceMesh must not be overlaid twice");
        Assert(DIYChefPlugin.Warnings.Count == 0, "Expected zero warnings for native-applied remote chef");
    }
}
