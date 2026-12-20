using System;
using UnityEngine;

namespace OC2DIYChef
{
    // The importer, disk cache and network codec keep their expanded corner layout.
    // Only compact a worker's private copy immediately before publishing it to Unity.
    internal static class MeshCompaction
    {
        static void Check(int i, Func<bool> cancelled)
        {
            if ((i & 4095) == 0 && cancelled != null && cancelled()) throw new OperationCanceledException();
        }

        // Keep mirrored UV islands separate when Unity recalculates tangents.
        static byte[] Orientations(ObjImporter.MeshData data, Func<bool> cancelled)
        {
            var sides = new byte[data.Vertices.Length];
            var t = data.Triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Check(i, cancelled);
                var a = data.UV[t[i]];
                var b = data.UV[t[i+1]];
                var c = data.UV[t[i+2]];
                double cross = ((double)b.x-a.x)*(c.y-a.y) - ((double)b.y-a.y)*(c.x-a.x);
                byte side = (byte)(cross < 0 ? 1 : cross > 0 ? 2 : 4);
                sides[t[i]] |= side;
                sides[t[i+1]] |= side;
                sides[t[i+2]] |= side;
            }
            return sides;
        }

        // Compare the stored components bit for bit. Unity's vector == uses a tolerance.
        internal static unsafe void Compact(ObjImporter.MeshData data, Func<bool> cancelled)
        {
            int count = data.Vertices.Length;
            if (data.Normals.Length != count || data.UV.Length != count || data.Triangles.Length % 3 != 0)
                throw new FormatException("Mesh attribute counts");
            if (count < 2) return;
            var sides = Orientations(data, cancelled);
            var map = new int[count];
            var slots = new int[checked(count * 2 + 1)];
            int used = 0;
            fixed (Vector3* positions = data.Vertices, normals = data.Normals)
            fixed (Vector2* uvs = data.UV)
            {
                for (int i = 0; i < count; i++)
                {
                    Check(i, cancelled);
                    uint* p = (uint*)(positions + i), n = (uint*)(normals + i), uv = (uint*)(uvs + i);
                    uint hash = sides[i];
                    unchecked
                    {
                        hash = ((hash * 16777619 ^ p[0]) * 16777619 ^ p[1]) * 16777619 ^ p[2];
                        hash = ((hash * 16777619 ^ n[0]) * 16777619 ^ n[1]) * 16777619 ^ n[2];
                        hash = (hash * 16777619 ^ uv[0]) * 16777619 ^ uv[1];
                    }
                    int slot = (int)(hash % (uint)slots.Length);
                    int index = used;
                    // Bound work even for untrusted packages with colliding entries.
                    // A full probe keeps the vertex rather than merging unequal data.
                    for (int probe = 0; probe < 32; probe++)
                    {
                        int j = slots[slot] - 1;
                        if (j < 0) { slots[slot] = used + 1; break; }
                        uint* q = (uint*)(positions + j), m = (uint*)(normals + j), v = (uint*)(uvs + j);
                        if (sides[i] == sides[j] && p[0] == q[0] && p[1] == q[1] && p[2] == q[2] &&
                            n[0] == m[0] && n[1] == m[1] && n[2] == m[2] && uv[0] == v[0] && uv[1] == v[1])
                        {
                            index = j;
                            break;
                        }
                        if (++slot == slots.Length) slot = 0;
                    }
                    map[i] = index;
                    if (index != used) continue;
                    positions[used] = positions[i];
                    normals[used] = normals[i];
                    uvs[used] = uvs[i];
                    sides[used++] = sides[i];
                }
            }
            if (used == count) return;
            for (int i = 0; i < data.Triangles.Length; i++)
            {
                Check(i, cancelled);
                data.Triangles[i] = map[data.Triangles[i]];
            }
            Array.Resize(ref data.Vertices, used);
            Array.Resize(ref data.Normals, used);
            Array.Resize(ref data.UV, used);
        }
    }
}
