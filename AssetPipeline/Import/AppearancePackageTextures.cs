using System;
using System.Collections.Generic;
using System.IO;

namespace OC2DIYChef
{
    internal static partial class AppearancePackage
    {
        internal const byte PackageFormatV2 = 2;
        internal const byte PackageFormatV3 = 3;
        const int ProtocolV1GeometryLimit = 32 * 1024 * 1024;
        const int ProtocolV1DecodedLimit = 64 * 1024 * 1024;

        sealed class EncodedTexture
        {
            internal int Width, Height;
            internal byte[] Data;
        }

        // Resolve exactly as the renderer does. A distinct Body takes precedence over Head,
        // even if a specific Body_* texture happens to match Head.
        static bool UsesFallback(Dictionary<string, string> digests, string name)
        {
            if (name == "Head" || name == "Hat") return false;
            string fallback;
            if (name.StartsWith("Body_", StringComparison.Ordinal) && digests.TryGetValue("Body", out fallback))
                return digests[name] == fallback;
            return digests.TryGetValue("Head", out fallback) && digests[name] == fallback;
        }

        static void WriteTextures(BinaryWriter writer, SortedDictionary<string, string> textures,
            int budget, Func<bool> cancelled)
        {
            var digests = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in textures)
            {
                Cancel(cancelled);
                using (var file = File.OpenRead(pair.Value))
                    digests.Add(pair.Key, Convert.ToBase64String(AssetHash.Compute(file)));
            }
            var entries = new SortedDictionary<string, EncodedTexture>(StringComparer.Ordinal);
            var unique = new Dictionary<string, EncodedTexture>();
            long size = writer.BaseStream.Length + 1;
            using (var pixels = new NativePixelBuffer(AppearanceCodec.MaxEdge * AppearanceCodec.MaxEdge * 4))
            {
                foreach (var pair in textures)
                {
                    Cancel(cancelled);
                    if (UsesFallback(digests, pair.Key)) continue;
                    string digest = digests[pair.Key];
                    EncodedTexture image;
                    if (!unique.TryGetValue(digest, out image))
                    {
                        image = new EncodedTexture();
                        AppearanceCodec.ReadPng(pair.Value, pixels, out image.Width, out image.Height);
                        Cancel(cancelled);
                        AppearanceLimitException.Charge(ref budget, image.Width * image.Height * 4);
                        image.Data = AppearanceCodec.WebP(pixels, image.Width, image.Height);
                        unique.Add(digest, image);
                        size += image.Data.Length;
                        AppearanceLimitException.CheckTransfer(size);
                    }
                    entries.Add(pair.Key, image);
                }
            }
            // Packages without aliases are byte-identical for both generations.
            if (entries.Count != unique.Count)
            {
                long end = writer.BaseStream.Position;
                writer.BaseStream.Position = 4;
                writer.Write(PackageFormatV3);
                writer.BaseStream.Position = end;
            }
            int position = 0;
            var indices = new Dictionary<EncodedTexture, int>();
            writer.Write((byte)entries.Count);
            foreach (var pair in entries)
            {
                Cancel(cancelled);
                position++;
                var image = pair.Value;
                Name(writer, pair.Key);
                writer.Write((ushort)image.Width);
                writer.Write((ushort)image.Height);
                int index;
                if (indices.TryGetValue(image, out index))
                {
                    writer.Write(-index);
                    continue;
                }
                indices.Add(image, position);
                writer.Write(image.Data.Length);
                AppearanceLimitException.CheckTransfer(writer.BaseStream.Length + image.Data.Length);
                writer.Write(image.Data);
            }
            AppearanceLimitException.CheckTransfer(writer.BaseStream.Length);
        }

        // Expand only the texture table. The already validated mesh and material bytes stay intact.
        static byte[] ProtocolV1Bytes(byte[] bytes, int offset, List<string> names, List<EncodedTexture> images)
        {
            if (bytes[4] == PackageFormatV2) return bytes;
            long length = offset;
            for (int i = 0; i < names.Count; i++)
                length += 9 + utf8.GetByteCount(names[i]) + images[i].Data.Length;
            if (length > MaxSize) return null;
            var result = new byte[(int)length];
            using (var writer = new BinaryWriter(new MemoryStream(result)))
            {
                writer.Write(bytes, 0, offset);
                result[4] = PackageFormatV2;
                for (int i = 0; i < names.Count; i++)
                {
                    Name(writer, names[i]);
                    var image = images[i];
                    writer.Write((ushort)image.Width);
                    writer.Write((ushort)image.Height);
                    writer.Write(image.Data.Length);
                    writer.Write(image.Data);
                }
            }
            return result;
        }
    }
}
