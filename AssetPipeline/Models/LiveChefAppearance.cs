using System;
using System.Collections.Generic;
using Team17.Online;
using UnityEngine;

namespace OC2DIYChef
{
    // After spawn the game retains references to the original Animator and attachment
    // transforms. Leave that hierarchy alive and bind visual parts to its skeleton.
    public sealed class LiveChefAppearance : MonoBehaviour
    {
        const ChefMeshReplacer.ChefModelType Kind = ChefMeshReplacer.ChefModelType.InGame;
        readonly List<Renderer> hidden = new List<Renderer>();
        ChefMeshReplacer replacer;
        GameObject overlay, model;
        ResourceCache waiting;
        User user;
        uint entity;
        int applied = ChefIdentity.Official;
        int failed = ChefIdentity.Official;
        float next;

        internal static void Bind(GameObject actor, User user, uint entity, int initialApplied = ChefIdentity.Official)
        {
            var live = actor.GetComponent<LiveChefAppearance>() ?? actor.AddComponent<LiveChefAppearance>();
            live.Restore();
            live.replacer = actor.GetComponent<ChefMeshReplacer>();
            live.failed = ChefIdentity.Official;
            live.user = user;
            live.entity = entity;
            live.next = 0;
            if (initialApplied != ChefIdentity.Official && live.replacer != null && live.replacer.ChefModel != null)
            {
                live.model = live.replacer.ChefModel;
                live.applied = initialApplied;
            }
            else
            {
                live.model = null;
            }
        }

        static bool Part(string name)
        {
            return name.StartsWith("Chef_", StringComparison.Ordinal) || name.StartsWith("Body", StringComparison.Ordinal) ||
                name.StartsWith("Hand_", StringComparison.Ordinal) || name == "Wheelchair";
        }

        static bool[] UsedBones(SkinnedMeshRenderer renderer, int boneCount)
        {
            var used = new bool[boneCount];
            var mesh = renderer != null ? renderer.sharedMesh : null;
            var weights = mesh != null ? mesh.boneWeights : null;
            if (weights == null || weights.Length == 0)
            {
                for (int i = 0; i < boneCount; i++) used[i] = true;
                return used;
            }
            for (int i = 0; i < weights.Length; i++)
            {
                var w = weights[i];
                if (w.weight0 > 0f && w.boneIndex0 >= 0 && w.boneIndex0 < boneCount) used[w.boneIndex0] = true;
                if (w.weight1 > 0f && w.boneIndex1 >= 0 && w.boneIndex1 < boneCount) used[w.boneIndex1] = true;
                if (w.weight2 > 0f && w.boneIndex2 >= 0 && w.boneIndex2 < boneCount) used[w.boneIndex2] = true;
                if (w.weight3 > 0f && w.boneIndex3 >= 0 && w.boneIndex3 < boneCount) used[w.boneIndex3] = true;
            }
            return used;
        }

        static Transform Bone(Transform original, Transform source, Transform target, bool required)
        {
            if (original == null) return null;
            if (original == source) return target;
            if (original.parent == null)
            {
                if (!required) return target;
                throw new FormatException("Bone outside chef");
            }
            var parent = Bone(original.parent, source, target, required);
            var bone = parent != null ? parent.Find(original.name) : null;
            if (bone == null) bone = target.FindChildRecursive(original.name);
            if (bone == null)
            {
                if (!required) return parent ?? target;
                throw new FormatException("Missing bone " + original.name);
            }
            return bone;
        }

        bool IsAttachmentCarrierSafeToSwap()
        {
            var carrier = GetComponent<PlayerAttachmentCarrier>();
            if (carrier == null) return false;
            // PlayerAttachmentCarrier only populates m_attachPoints on GameState.StartEntities.
            var defaultPoint = carrier.GetAttachPoint(PlayerAttachTarget.Default);
            if (defaultPoint == null || defaultPoint.childCount > 0) return false;
            var backPoint = carrier.GetAttachPoint(PlayerAttachTarget.Back);
            if (backPoint != null && backPoint.childCount > 0) return false;
            return true;
        }

        void Show(DIYChefAvatarData chef)
        {
            var prefab = chef.GetPrefab(Kind);
            var source = prefab.transform.Find("Mesh");
            var target = replacer.ChefModel.transform;
            var mesh = target.Find("Mesh");
            if (mesh == null || source == null || source.Find(chef.HeadName) == null) throw new FormatException("Missing mesh");
            overlay = new GameObject("DIYChefAppearance");
            overlay.SetActive(false);
            overlay.transform.SetParent(target, false);
            var parts = new GameObject("Mesh").transform;
            parts.SetParent(overlay.transform, false);
            parts.localPosition = mesh.localPosition;
            parts.localRotation = mesh.localRotation;
            parts.localScale = mesh.localScale;
            foreach (Transform part in source)
            {
                if (!Part(part.name)) continue;
                var clone = Instantiate(part.gameObject);
                clone.name = part.name;
                clone.transform.SetParent(parts, false);
                if (part.name == chef.HeadName) clone.SetActive(true);
                clone.SetObjectLayer(model.layer);
                foreach (var renderer in clone.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var bones = renderer.bones;
                    var used = UsedBones(renderer, bones.Length);
                    for (int i = 0; i < bones.Length; i++) bones[i] = Bone(bones[i], prefab.transform, target, used[i]);
                    renderer.bones = bones;
                    renderer.rootBone = Bone(renderer.rootBone, prefab.transform, target, false);
                }
            }
            ResourceUse.Attach(overlay, chef.Resources);
            var current = replacer.GetChefData();
            Patch.ChefMeshReplacerAssignBodyColourPatch(overlay, new GameSession.SelectedChefData(chef, current.Colour));
            parts.name = "DIYParts";
            foreach (Transform part in mesh)
                if (Part(part.name))
                    foreach (var renderer in part.GetComponentsInChildren<Renderer>(true))
                        if (renderer.enabled) { hidden.Add(renderer); renderer.enabled = false; }
            PlayerHats.Bind(gameObject, user);
        }

        void Pin(ResourceCache nextResource)
        {
            if (waiting == nextResource) return;
            if (waiting != null) waiting.References--;
            waiting = nextResource;
            if (waiting != null) waiting.References++;
        }

        void Restore()
        {
            Pin(null);
            if (overlay != null) { overlay.SetActive(false); Destroy(overlay); }
            overlay = null;
            foreach (var renderer in hidden) if (renderer != null) renderer.enabled = true;
            hidden.Clear();
            applied = ChefIdentity.Official;
        }

        void LateUpdate()
        {
            if (Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + 0.20f;
            int id = ChefIdentity.Official;
            try
            {
                var users = ClientUserSystem.m_Users;
                int index = users == null ? -1 : users.FindIndex(x => x == user && !x.IsLocal &&
                    (x.EntityID == entity || x.Entity2ID == entity));
                if (index < 0 || index >= 4 || replacer == null || replacer.ChefModel == null)
                { Restore(); return; }
                if (model != replacer.ChefModel) { Restore(); model = replacer.ChefModel; failed = ChefIdentity.Official; }
                id = DIYChefCustomisation.userDIYChefID[index];
                if (id != applied && overlay != null) Restore();
                if (waiting != null && (waiting.Chef == null || waiting.Chef.LocalID != id)) Pin(null);
                if (id < 0) { PlayerHats.Bind(gameObject, user); return; }
                if (id == applied || id == failed || id >= DIYChefCustomisation.diyChefs.Count) return;
                var chef = DIYChefCustomisation.diyChefs[id];
                var owner = GetComponent<PlayerHatOwner>();
                if (owner != null) owner.DefaultFallback = true;
                if (chef.Resources.Failed(Kind) || replacer.GetChefData() == null) { Pin(null); return; }
                if (!IsAttachmentCarrierSafeToSwap()) return;
                var animator = model.GetComponent<Animator>();
                if (animator == null || !animator.isActiveAndEnabled || !animator.isInitialized || animator.IsInTransition(0)) return;
                if (!chef.Resources.Ready(Kind)) { Pin(chef.Resources); ChefLoading.WarmGame(chef); return; }
                Show(chef);
                Pin(null);
                applied = id;
            }
            catch (Exception ex)
            {
                Restore();
                failed = id;
                DIYChefPlugin.Warn("Keeping original in-game appearance: " + ex.Message);
            }
        }

        void OnDestroy() { Restore(); }
    }
}
