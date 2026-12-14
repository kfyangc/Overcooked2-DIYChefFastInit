using System;
using System.IO;
using UnityEngine;

namespace OC2DIYChef
{
    // The importer's expanded corners carry independent UVs and normals. Keep their
    // order and encode triangle deltas so the common 0,2,1 pattern compresses well.
    internal static class AppearanceMesh
    {
        const int MaxCorners = 500000;
        internal static float Checked(float value)
        {
            if (float.IsNaN(value) || Math.Abs(value) > 1000000) throw new FormatException("Non-finite or excessive value");
            return value;
        }

        static void Normal(Vector3[] p, int i, int j, int k, out double x, out double y, out double z)
        {
            double a = (double)p[j].x - p[i].x, b = (double)p[j].y - p[i].y, c = (double)p[j].z - p[i].z;
            double d = (double)p[k].x - p[i].x, e = (double)p[k].y - p[i].y, f = (double)p[k].z - p[i].z;
            x = b*f - c*e; y = c*d - a*f; z = a*e - b*d;
        }

        static bool Safe(ObjImporter.MeshData original, Vector3[] restored)
        {
            int[] t = original.Triangles;
            for (int n = 0; n < t.Length; n += 3)
            {
                double a,b,c,d,e,f;
                Normal(original.Vertices, t[n], t[n+1], t[n+2], out a, out b, out c);
                Normal(restored, t[n], t[n+1], t[n+2], out d, out e, out f);
                if (a*d + b*e + c*f <= 0 && (a != 0 || b != 0 || c != 0 || d != 0 || e != 0 || f != 0))
                    return false;
            }
            return true;
        }

        static float Component(ObjImporter.MeshData data, int i, int axis)
        {
            switch (axis)
            {
                case 0: return data.Vertices[i].x;
                case 1: return data.Vertices[i].y;
                case 2: return data.Vertices[i].z;
                case 3: return data.Normals[i].x;
                case 4: return data.Normals[i].y;
                case 5: return data.Normals[i].z;
                case 6: return data.UV[i].x;
                default: return data.UV[i].y;
            }
        }

        static float Restore(float lo, float hi, ushort value)
        {
            return (float)(lo + ((double)hi - lo) * value / 65535);
        }

        static unsafe byte[] Encode(ObjImporter.MeshData data, bool quantized)
        {
            int n = data.Vertices.Length, count = data.Triangles.Length;
            if (n > MaxCorners || count > n * 3 || count % 3 != 0) throw new FormatException("Mesh size");
            int stride = quantized ? 2 : 4;
            byte[] buffer = new byte[64 + n * 8 * stride + count * 4];
            var positions = quantized ? new Vector3[n] : null;
            fixed (byte* bytes = buffer)
            {
                for (int axis = 0; axis < 8; axis++)
                {
                    byte* start = bytes + 64 + axis * stride;
                    if (!quantized)
                    {
                        for (int i = 0; i < n; i++) ((float*)start)[i * 8] = Checked(Component(data, i, axis));
                        continue;
                    }
                    float lo = n == 0 ? 0 : Component(data, 0, axis), hi = lo;
                    for (int i = 0; i < n; i++)
                    {
                        float value = Checked(Component(data, i, axis));
                        if (value < lo) lo = value;
                        if (value > hi) hi = value;
                    }
                    ((float*)bytes)[axis*2] = lo;
                    ((float*)bytes)[axis*2+1] = hi;
                    for (int i = 0; i < n; i++)
                    {
                        float original = Component(data, i, axis);
                        ushort q = hi == lo ? (ushort)0 :
                            (ushort)Math.Round(((double)original - lo) * 65535 / ((double)hi - lo));
                        ((ushort*)start)[i * 8] = q;
                        float restored = Restore(lo, hi, q);
                        if (Math.Abs(restored - original) > (axis >= 6 ? 0.00005f : 0.0001f)) return null;
                        if (axis == 0) positions[i].x = restored;
                        if (axis == 1) positions[i].y = restored;
                        if (axis == 2) positions[i].z = restored;
                    }
                }
                int* indices = (int*)(bytes + 64 + n*8*stride);
                int previous = 0;
                for (int i = 0; i < count; i++)
                {
                    int index = data.Triangles[i];
                    if ((uint)index >= (uint)n) throw new FormatException("Mesh index");
                    indices[i] = index - previous;
                    previous = index;
                }
            }
            return !quantized || Safe(data, positions) ? buffer : null;
        }

        internal static bool Write(BinaryWriter writer, ObjImporter.MeshData data)
        {
            byte[] raw = Encode(data, true);
            bool quantized = raw != null;
            if (!quantized) raw = Encode(data, false);
            var compressed = AppearanceCodec.Compress(raw);
            writer.Write(data.Vertices.Length);
            writer.Write(data.Triangles.Length);
            writer.Write(quantized);
            writer.Write(compressed.Length);
            writer.Write(compressed);
            return quantized;
        }

        internal static unsafe ObjImporter.MeshData Read(BinaryReader reader, ref int budget)
        {
            int n = reader.ReadInt32(), count = reader.ReadInt32();
            int mode = reader.ReadByte(), length = reader.ReadInt32();
            if (n < 0 || n > MaxCorners || count < 0 || count > n*3 || count % 3 != 0 ||
                mode > 1 || length < 1 || length > reader.BaseStream.Length - reader.BaseStream.Position)
                throw new FormatException("Mesh header");
            budget -= n*32 + count*4;
            if (budget < 0) throw new FormatException("Geometry budget");
            int stride = mode == 1 ? 2 : 4;
            var buffer = AppearanceCodec.Decompress(reader.ReadBytes(length), 64 + n*8*stride + count*4);
            var result = new ObjImporter.MeshData { Vertices = new Vector3[n], Normals = new Vector3[n],
                UV = new Vector2[n], Triangles = new int[count] };
            fixed (byte* bytes = buffer)
            fixed (Vector3* v = result.Vertices, normals = result.Normals)
            fixed (Vector2* uv = result.UV)
            {
                for (int axis = 0; axis < 8; axis++)
                {
                    byte* start = bytes + 64 + axis * stride;
                    float lo = Checked(((float*)bytes)[axis*2]), hi = Checked(((float*)bytes)[axis*2+1]);
                    if (lo > hi) throw new FormatException("Mesh bounds");
                    for (int i = 0; i < n; i++)
                    {
                        float value = mode == 1 ? Restore(lo, hi, ((ushort*)start)[i * 8]) : Checked(((float*)start)[i * 8]);
                        if (axis < 3) ((float*)v)[3*i+axis] = value;
                        else if (axis < 6) ((float*)normals)[3*i+axis-3] = value;
                        else ((float*)uv)[2*i+axis-6] = value;
                    }
                }
                int* deltas = (int*)(bytes + 64 + n*8*stride);
                int previous = 0;
                for (int i = 0; i < count; i++)
                {
                    previous = checked(previous + deltas[i]);
                    if ((uint)previous >= (uint)n) throw new FormatException("Mesh index");
                    result.Triangles[i] = previous;
                }
            }
            return result;
        }
    }
}
