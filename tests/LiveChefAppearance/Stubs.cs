using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace UnityEngine
{
    public struct Vector3
    {
        public float x, y, z;
    }

    public struct Quaternion
    {
        public float x, y, z, w;
    }

    public struct BoneWeight
    {
        public int boneIndex0, boneIndex1, boneIndex2, boneIndex3;
        public float weight0, weight1, weight2, weight3;
    }

    public class Object
    {
        public string name = "";
        public bool Destroyed;

        public static GameObject Instantiate(GameObject original)
        {
            return original.CloneTree();
        }

        public static void Destroy(Object obj)
        {
            if (obj != null) obj.Destroyed = true;
            var go = obj as GameObject;
            if (go != null) go.transform.SetParent(null, false);
        }
    }

    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform { get { return gameObject != null ? gameObject.transform : null; } }

        public T GetComponent<T>() where T : Component
        {
            return gameObject == null ? null : gameObject.GetComponent<T>();
        }

        public T[] GetComponentsInChildren<T>(bool includeInactive = false) where T : Component
        {
            return gameObject == null ? new T[0] : gameObject.GetComponentsInChildren<T>(includeInactive);
        }
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
        public bool isActiveAndEnabled { get { return enabled && gameObject != null && gameObject.activeSelf; } }
    }

    public class MonoBehaviour : Behaviour { }

    public class Renderer : Component
    {
        public bool enabled = true;
    }

    public sealed class Mesh : Object
    {
        public BoneWeight[] boneWeights = new BoneWeight[0];
    }

    public sealed class SkinnedMeshRenderer : Renderer
    {
        public Transform[] bones = new Transform[0];
        public Transform rootBone;
        public Mesh sharedMesh;
    }

    public sealed class Animator : Behaviour
    {
        public bool isInitialized = true;
        public bool InTransition;
        public bool IsInTransition(int layerIndex) { return InTransition; }
    }

    public sealed class Transform : Component, IEnumerable
    {
        readonly List<Transform> children = new List<Transform>();
        public Transform parent { get; private set; }
        public Vector3 localPosition;
        public Quaternion localRotation;
        public Vector3 localScale;
        public int childCount { get { return children.Count; } }

        public void SetParent(Transform next, bool worldPositionStays)
        {
            if (parent != null) parent.children.Remove(this);
            parent = next;
            if (next != null) next.children.Add(this);
        }

        public Transform GetChild(int index) { return children[index]; }

        public Transform Find(string childName)
        {
            for (int i = 0; i < children.Count; i++)
                if (children[i].name == childName) return children[i];
            return null;
        }

        public IEnumerator GetEnumerator() { return children.GetEnumerator(); }
    }

    public sealed class GameObject : Object
    {
        readonly List<Component> components = new List<Component>();
        public readonly Transform transform;
        public bool activeSelf = true;
        public int layer;

        public GameObject(string objectName = "")
        {
            name = objectName;
            transform = new Transform { gameObject = this, name = objectName };
        }

        public void SetActive(bool value) { activeSelf = value; }

        public T GetComponent<T>() where T : Component
        {
            for (int i = 0; i < components.Count; i++)
                if (components[i] is T) return (T)components[i];
            return null;
        }

        public T AddComponent<T>() where T : Component, new()
        {
            var part = new T { gameObject = this, name = name };
            components.Add(part);
            return part;
        }

        public T[] GetComponentsInChildren<T>(bool includeInactive = false) where T : Component
        {
            var result = new List<T>();
            Collect(this, includeInactive, result);
            return result.ToArray();
        }

        static void Collect<T>(GameObject node, bool includeInactive, List<T> result) where T : Component
        {
            if (!includeInactive && !node.activeSelf) return;
            for (int i = 0; i < node.components.Count; i++)
                if (node.components[i] is T) result.Add((T)node.components[i]);
            for (int i = 0; i < node.transform.childCount; i++)
                Collect(node.transform.GetChild(i).gameObject, includeInactive, result);
        }

        internal GameObject CloneTree()
        {
            var copy = new GameObject(name) { activeSelf = activeSelf, layer = layer };
            copy.transform.localPosition = transform.localPosition;
            copy.transform.localRotation = transform.localRotation;
            copy.transform.localScale = transform.localScale;
            for (int i = 0; i < components.Count; i++)
            {
                var smr = components[i] as SkinnedMeshRenderer;
                if (smr != null)
                {
                    var clonedSmr = copy.AddComponent<SkinnedMeshRenderer>();
                    clonedSmr.enabled = smr.enabled;
                    clonedSmr.bones = smr.bones != null ? (Transform[])smr.bones.Clone() : new Transform[0];
                    clonedSmr.rootBone = smr.rootBone;
                    clonedSmr.sharedMesh = smr.sharedMesh;
                }
                else if (components[i] is Renderer)
                {
                    var clonedRenderer = copy.AddComponent<Renderer>();
                    clonedRenderer.enabled = ((Renderer)components[i]).enabled;
                }
            }
            for (int i = 0; i < transform.childCount; i++)
            {
                var childCopy = transform.GetChild(i).gameObject.CloneTree();
                childCopy.transform.SetParent(copy.transform, false);
            }
            return copy;
        }
    }

    public static class Time
    {
        public static float realtimeSinceStartup;
    }
}

public static class GameObjectUtils
{
    public static void SetObjectLayer(this GameObject obj, int layer)
    {
        obj.layer = layer;
        for (int i = 0; i < obj.transform.childCount; i++)
            obj.transform.GetChild(i).gameObject.SetObjectLayer(layer);
    }

    public static Transform FindChildRecursive(this Transform root, string targetName)
    {
        if (root == null) return null;
        for (int i = 0; i < root.childCount; i++)
        {
            var child = root.GetChild(i);
            if (child.name == targetName) return child;
            var nested = child.FindChildRecursive(targetName);
            if (nested != null) return nested;
        }
        return null;
    }
}

public enum PlayerAttachTarget
{
    Default = 0,
    Back = 1
}

public sealed class PlayerAttachmentCarrier : MonoBehaviour
{
    readonly Transform[] attachPoints = new Transform[2];

    public void SetAttachPoint(PlayerAttachTarget target, Transform point)
    {
        attachPoints[(int)target] = point;
    }

    public Transform GetAttachPoint(PlayerAttachTarget target)
    {
        return attachPoints[(int)target];
    }
}

public sealed class ClientPlayerAttachmentCarrier : MonoBehaviour
{
    public PlayerAttachmentCarrier AttachmentCarrier;

    // Mirrors Assembly-CSharp: dereferences AttachmentCarrier.GetAttachPoint(target).childCount directly.
    public bool HasAttachment(PlayerAttachTarget target)
    {
        return AttachmentCarrier.GetAttachPoint(target).childCount > 0;
    }
}

public class ChefAvatarData
{
    public string HeadName = "Chef_Fox";
}

public sealed class ChefColourData { }

public static class GameSession
{
    public sealed class SelectedChefData
    {
        public ChefAvatarData Character;
        public ChefColourData Colour;

        public SelectedChefData(ChefAvatarData character, ChefColourData colour)
        {
            Character = character;
            Colour = colour;
        }
    }
}

public sealed class ChefMeshReplacer : MonoBehaviour
{
    public enum ChefModelType { InGame, FrontEnd, UI }
    public GameObject ChefModel;
    public GameSession.SelectedChefData Data;
    public GameSession.SelectedChefData GetChefData() { return Data; }
}

namespace Team17.Online
{
    public sealed class User
    {
        public bool IsLocal;
        public uint EntityID;
        public uint Entity2ID;
    }

    public sealed class UserList
    {
        public User[] _items = new User[0];
        public int Count { get { return _items.Length; } }

        public int FindIndex(Func<User, bool> match)
        {
            for (int i = 0; i < _items.Length; i++)
                if (match(_items[i])) return i;
            return -1;
        }
    }

    public static class ClientUserSystem
    {
        public static UserList m_Users = new UserList();
    }
}

namespace OC2DIYChef
{
    internal sealed class ResourceCache
    {
        public DIYChefAvatarData Chef;
        public int References;
        public bool IsReady = true;
        public bool IsFailed = false;

        public bool Ready(ChefMeshReplacer.ChefModelType type) { return IsReady; }
        public bool Failed(ChefMeshReplacer.ChefModelType type) { return IsFailed; }
    }

    public sealed class DIYChefAvatarData : ChefAvatarData
    {
        public int LocalID;
        internal ResourceCache Resources = new ResourceCache();
        public GameObject InGamePrefab;

        public GameObject GetPrefab(ChefMeshReplacer.ChefModelType type) { return InGamePrefab; }
    }

    public sealed class PlayerHatOwner : MonoBehaviour
    {
        internal bool DefaultFallback;
    }

    internal static class PlayerHats
    {
        public static int BindCalls;
        internal static void Bind(GameObject actor, Team17.Online.User user)
        {
            BindCalls++;
            var owner = actor.GetComponent<PlayerHatOwner>() ?? actor.AddComponent<PlayerHatOwner>();
            owner.DefaultFallback = false;
        }
    }

    internal static class ResourceUse
    {
        public static int AttachCalls;
        internal static void Attach(GameObject model, ResourceCache resource) { AttachCalls++; }
    }

    internal static class ChefLoading
    {
        public static int WarmGameCalls;
        internal static void WarmGame(DIYChefAvatarData chef) { WarmGameCalls++; }
    }

    internal static class Patch
    {
        public static int AssignBodyColourCalls;
        public static bool ChefMeshReplacerAssignBodyColourPatch(GameObject root, GameSession.SelectedChefData data)
        {
            AssignBodyColourCalls++;
            root.SetActive(true);
            return false;
        }
    }

    internal static class DIYChefPlugin
    {
        public static readonly List<string> Warnings = new List<string>();
        internal static void Warn(string message) { Warnings.Add(message); }
    }

    public static class DIYChefCustomisation
    {
        public static readonly List<DIYChefAvatarData> diyChefs = new List<DIYChefAvatarData>();
        public static int[] userDIYChefID = { -1, -1, -1, -1 };
    }
}
