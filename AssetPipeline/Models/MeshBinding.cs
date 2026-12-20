using System;
using UnityEngine;

namespace OC2DIYChef
{
    internal sealed class MeshBinding
    {
        readonly ObjImporter.MeshData source;
        readonly bool bodyWeights;
        readonly string[] boneNames;
        readonly Mesh mesh;

        MeshBinding(ObjImporter.MeshData source, bool bodyWeights, string[] boneNames, Mesh mesh)
        {
            this.source = source;
            this.bodyWeights = bodyWeights;
            this.boneNames = boneNames;
            this.mesh = mesh;
        }

        // BindPoses is keyed by bone name. SkinWeights depends only on the
        // immutable positions and the body flag. Transforms belong to each rig.
        internal static Mesh Find(ResourceCache resources, ObjImporter.MeshData geometry, bool body, string[] names)
        {
            foreach (var binding in resources.Bindings)
            {
                if (binding.source != geometry || binding.bodyWeights != body ||
                    binding.boneNames.Length != names.Length) continue;
                int i = 0;
                while (i < names.Length && binding.boneNames[i] == names[i]) i++;
                if (i == names.Length) return binding.mesh;
            }
            return null;
        }

        internal static long EstimatedBytes(ObjImporter.MeshData geometry)
        {
            return (geometry.EstimatedBytes + geometry.Vertices.LongLength * 48) * 2;
        }

        internal static void Bind(ResourceCache resources, ObjImporter.MeshData geometry,
            SkinnedMeshRenderer renderer, string name, Transform[] bones, bool body)
        {
            var names = new string[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) throw new FormatException(name + ": missing binding bone");
                names[i] = bones[i].name;
            }
            Mesh mesh = Find(resources, geometry, body, names);
            bool reused = mesh != null;
            if (!reused)
            {
                var bindposes = new Matrix4x4[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    bindposes[i] = BindPoses.GetMatrix(names[i]);
                    if (Math.Abs(bindposes[i].determinant) < 0.00001f)
                        throw new FormatException(name + ": no bind pose for " + names[i]);
                }
                var weights = SkinWeights.Create(geometry.Vertices, body);
                mesh = resources.Own(ObjImporter.CreateMesh(geometry, weights, bindposes), EstimatedBytes(geometry));
                mesh.name = name;
                resources.Bindings.Add(new MeshBinding(geometry, body, names, mesh));
            }
            // Detach imported renderer data before assigning the new skin layout.
            renderer.sharedMesh = null;
            renderer.bones = bones;
            renderer.quality = body ? SkinQuality.Bone2 : SkinQuality.Bone1;
            renderer.sharedMesh = mesh;
            renderer.localBounds = mesh.bounds;
            // Keep CPU mesh data for the target player's skinning path. Eviction owns its lifetime.
            // In particular, do not UploadMeshData(true) on a prefab before cloning its renderer.
            if (ChefLoading.Diagnostics)
                DIYChefPlugin.Log("Bind " + resources.Name + "/" + name + " vertices=" + geometry.Vertices.Length +
                    " bones=" + bones.Length + " readable=" + mesh.isReadable + " reused=" + reused);
        }
    }
}
