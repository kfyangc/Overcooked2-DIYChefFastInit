using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections.Generic;

namespace OC2DIYChef
{
    internal static partial class AppearancePackage
    {
        internal const int MaxSize = 8 * 1024 * 1024;
        const int Magic = 0x50414344;
        const int MaxParts = 24;
        const int MaxProperties = 64;
        static readonly UTF8Encoding utf8 = new UTF8Encoding(false, true);

        internal static string Digest(byte[] bytes) { return Convert.ToBase64String(AssetHash.Compute(bytes)); }

        static void Check(bool ok)
        {
            if (!ok) throw new FormatException("Invalid appearance package");
        }

        static void Cancel(Func<bool> cancelled)
        {
            if (cancelled != null && cancelled()) throw new OperationCanceledException();
        }

        static void Name(BinaryWriter writer, string value)
        {
            byte[] bytes = utf8.GetBytes(value);
            Check(bytes.Length <= 128);
            writer.Write((byte)bytes.Length);
            writer.Write(bytes);
        }

        static string Name(BinaryReader reader)
        {
            int size = reader.ReadByte();
            Check(size <= 128);
            byte[] bytes = reader.ReadBytes(size);
            Check(bytes.Length == size);
            string name = utf8.GetString(bytes);
            Check(name.IndexOf('\0') < 0);
            return name;
        }

        static void Material(BinaryWriter writer, string file)
        {
            var values = new SortedDictionary<string, float>(StringComparer.Ordinal);
            foreach (string line in File.ReadAllLines(file))
            {
                int equals = line.IndexOf('=');
                float value;
                if (equals > 0 && float.TryParse(line.Substring(equals+1), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out value))
                    values[line.Substring(0, equals)] = AppearanceMesh.Checked(value);
            }
            Check(values.Count <= MaxProperties);
            writer.Write((byte)values.Count);
            foreach (var pair in values) { Name(writer, pair.Key); writer.Write(pair.Value); }
        }

        internal static byte[] Encode(AppearanceSource source, Func<bool> cancelled)
        {
            string hash = source.Hash ?? source.Compute();
            bool hat = source.Hat != null;
            var files = new Dictionary<string, string>(StringComparer.Ordinal);
            var parts = source.Parts(files);
            Check(parts.Count <= MaxParts && (hat || parts.Contains("Head")));
            var textures = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var materials = new SortedDictionary<string, string>(StringComparer.Ordinal);
            using (var bytes = new MemoryStream())
            using (var writer = new BinaryWriter(bytes))
            {
                writer.Write(Magic);
                writer.Write(PackageFormatV2);
                writer.Write(hat);
                writer.Write(Convert.FromBase64String(hash));
                Name(writer, source.Body ?? "");
                int budget = AppearanceLimitException.DecodedLimit;
                writer.Write((byte)parts.Count);
                foreach (var part in parts)
                {
                    Cancel(cancelled);
                    Name(writer, hat ? "Hat" : part);
                    string texture = source.Hat ?? AppearanceSource.Resolve(files, "t_", part, ".png");
                    string material = source.Hat ?? AppearanceSource.Resolve(files, "m_", part, ".txt");
                    textures[hat ? "Hat" : texture] = files["t_" + texture + ".png"];
                    materials[hat ? "Hat" : material] = files["m_" + material + ".txt"];
                    bool hit;
                    var mesh = AssetDiskCache.ReadMesh(files[part + ".obj"], cancelled, out hit);
                    AppearanceLimitException.Charge(ref budget, (int)mesh.EstimatedBytes);
                    AppearanceMesh.Write(writer, mesh);
                    AppearanceLimitException.CheckTransfer(bytes.Length);
                }
                writer.Write((byte)materials.Count);
                foreach (var pair in materials)
                {
                    Name(writer, pair.Key);
                    Material(writer, pair.Value);
                }
                WriteTextures(writer, textures, budget, cancelled);
                writer.Flush();
                Cancel(cancelled);
                Check(hash == source.Compute());
                return bytes.ToArray();
            }
        }

        internal static string Header(BinaryReader reader, string source, bool hat)
        {
            Check(reader.ReadInt32() == Magic);
            byte format = reader.ReadByte();
            Check(format == PackageFormatV2 || format == PackageFormatV3);
            Check(reader.ReadByte() == (hat ? 1 : 0));
            Check(Convert.ToBase64String(reader.ReadBytes(32)) == source);
            string body = Name(reader);
            Check(hat ? body == "" : body.StartsWith("Chef_", StringComparison.Ordinal));
            return body;
        }

        static bool Has<T>(Dictionary<string, T> map, string prefix, string part, bool hat)
        {
            return map.ContainsKey(prefix + part) || (!hat && (map.ContainsKey(prefix + "Head") ||
                part.StartsWith("Body_", StringComparison.Ordinal) && map.ContainsKey(prefix + "Body")));
        }

        static string Part(BinaryReader reader, string hat, Predicate<string> allowed, bool shared)
        {
            string part = Name(reader);
            Check(hat != null ? part == "Hat" : allowed(part) || shared && part == "Body");
            return hat ?? part;
        }

        internal static RawResources Decode(byte[] bytes, string expected, string source, string hat,
            Predicate<string> allowed, Func<bool> cancelled, out string body, bool validateOnly = false,
            Action<byte[]> v1Package = null)
        {
            Check(bytes.Length <= MaxSize && expected == Digest(bytes));
            var raw = new RawResources();
            try
            {
                using (var stream = new MemoryStream(bytes, false))
                using (var reader = new BinaryReader(stream))
                {
                    body = Header(reader, source, hat != null);
                    int count = reader.ReadByte(), budget = AppearanceLimitException.DecodedLimit;
                    Check(count > 0 && count <= MaxParts);
                    for (int i = 0; i < count; i++)
                    {
                        Cancel(cancelled);
                        string name = Part(reader, hat, allowed, false);
                        raw.Meshes.Add(name, AppearanceMesh.Read(reader, ref budget));
                    }
                    Check(raw.Meshes.ContainsKey(hat ?? "Head"));
                    int materials = reader.ReadByte();
                    Check(materials > 0 && materials <= count);
                    for (int i = 0; i < materials; i++)
                    {
                        string name = Part(reader, hat, allowed, true);
                        var values = new Dictionary<string, float>();
                        int n = reader.ReadByte();
                        Check(n <= MaxProperties);
                        for (int j = 0; j < n; j++) values.Add(Name(reader), AppearanceMesh.Checked(reader.ReadSingle()));
                        raw.Materials.Add("m_" + name, values);
                    }
                    int textures = reader.ReadByte();
                    Check(textures > 0 && textures <= count);
                    var owners = new Dictionary<string, string>();
                    var names = new Dictionary<string, string>();
                    int offset = (int)stream.Position;
                    int geometry = AppearanceLimitException.DecodedLimit - budget;
                    int v1Remaining = ProtocolV1DecodedLimit - geometry;
                    var keys = new List<string>();
                    var images = new List<EncodedTexture>();
                    for (int i = 0; i < textures; i++)
                    {
                        Cancel(cancelled);
                        string name = Part(reader, hat, allowed, true);
                        int w = reader.ReadUInt16(), h = reader.ReadUInt16(), length = reader.ReadInt32();
                        Check(w > 0 && h > 0 && w <= AppearanceCodec.MaxEdge && h <= AppearanceCodec.MaxEdge);
                        string key = "t_" + name;
                        Check(!names.ContainsKey(key));
                        v1Remaining -= w*h*4;
                        keys.Add(name);
                        if (length < 0)
                        {
                            Check(bytes[4] == PackageFormatV3 && length >= -i);
                            int index = -length - 1;
                            var image = images[index];
                            string target = names["t_" + keys[index]];
                            Check(image.Width == w && image.Height == h);
                            images.Add(image);
                            names.Add(key, target);
                            raw.TextureAliases.Add(key, target);
                            continue;
                        }
                        Check(length > 0 && length <= stream.Length - stream.Position);
                        byte[] webp = reader.ReadBytes(length);
                        images.Add(new EncodedTexture { Width = w, Height = h, Data = webp });
                        string digest = w + "/" + h + "/" + Digest(webp), owner;
                        if (owners.TryGetValue(digest, out owner))
                        {
                            names.Add(key, owner);
                            raw.TextureAliases.Add(key, owner);
                            continue;
                        }
                        names.Add(key, key);
                        owners.Add(digest, key);
                        AppearanceLimitException.Charge(ref budget, w*h*4);
                        var input = new RawTexture { FromPackage = true };
                        raw.Textures.Add(key, input);
                        var texture = AppearanceTexture.Load(webp, w, h, cancelled);
                        if (validateOnly) texture.Dispose();
                        else input.Cached = texture;
                    }
                    Check(stream.Position == stream.Length);
                    foreach (string part in raw.Meshes.Keys)
                        Check(Has(names, "t_", part, hat != null) && Has(raw.Materials, "m_", part, hat != null));
                    Cancel(cancelled);
                    if (v1Package != null && geometry <= ProtocolV1GeometryLimit && v1Remaining >= 0)
                        v1Package(ProtocolV1Bytes(bytes, offset, keys, images));
                    return raw;
                }
            }
            catch { raw.Dispose(); throw; }
        }
    }
}
