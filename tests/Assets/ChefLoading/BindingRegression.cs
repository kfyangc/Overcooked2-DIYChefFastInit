using System;
using OC2DIYChef;
using UnityEngine;

static class BindingRegression
{
    static void Require(bool ok, string message) { if (!ok) throw new Exception(message); }

    internal static void Run()
    {
        var cache = new ResourceCache();
        var geometry = new ObjImporter.MeshData();
        var a = new SkinnedMeshRenderer();
        var b = new SkinnedMeshRenderer();
        var first = new[] { new Transform("Body_Top"), new Transform("Jnt_Body") };
        var second = new[] { new Transform("Body_Top"), new Transform("Jnt_Body") };
        MeshBinding.Bind(cache, geometry, a, "Body", first, true);
        int bytes = cache.Bytes;
        MeshBinding.Bind(cache, geometry, b, "Body", second, true);
        Require(a.sharedMesh != null && a.sharedMesh == b.sharedMesh && bytes > 0 && cache.Bytes == bytes,
            "one mesh and one budget charge per compatible binding");
        Require(a.bones == first && b.bones == second, "each renderer keeps its own skeleton");
        MeshBinding.Bind(cache, geometry, b, "Body", second, false);
        Require(a.sharedMesh != b.sharedMesh, "rigid and weighted layouts must differ");
        Array.Reverse(second);
        MeshBinding.Bind(cache, geometry, b, "Body", second, true);
        Require(a.sharedMesh != b.sharedMesh, "bone order matters");
        MeshBinding.Bind(cache, new ObjImporter.MeshData(), b, "Body", first, true);
        Require(a.sharedMesh != b.sharedMesh, "different geometry must not alias");
        MeshBinding.Bind(new ResourceCache(), geometry, b, "Body", first, true);
        Require(a.sharedMesh != b.sharedMesh, "mesh ownership cannot cross cache entries");
    }
}

namespace UnityEngine
{
    class Transform { public string name; public Transform(string value) { name = value; } }
    class Mesh { public string name; public bool isReadable = true; public object bounds = new object(); }
    class Matrix4x4 { public float determinant = 1; }
    enum SkinQuality { Bone1, Bone2 }
    class SkinnedMeshRenderer
    {
        public Mesh sharedMesh;
        public Transform[] bones;
        public SkinQuality quality;
        public object localBounds;
    }
}

namespace OC2DIYChef
{
    static class BindPoses { public static Matrix4x4 GetMatrix(string name) { return new Matrix4x4(); } }
    static class SkinWeights { public static object Create(int[] vertices, bool body) { return new object(); } }
    static class ObjImporter
    {
        public class MeshData { public int[] Vertices = new int[3]; public long EstimatedBytes = 108; }
        public static Mesh CreateMesh(MeshData geometry, object weights, Matrix4x4[] poses) { return new Mesh(); }
    }
}
