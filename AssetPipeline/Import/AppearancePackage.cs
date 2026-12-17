using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections.Generic;

namespace OC2DIYChef
{
    internal static class AppearancePackage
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
                writer.Write(AppearanceSource.ResourceFormatVersion);
                writer.Write(hat);
                writer.Write(Convert.FromBase64String(hash));
                Name(writer, source.Body ?? "");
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
                    AppearanceMesh.Write(writer, mesh);
                    Check(bytes.Length <= MaxSize);
                }
                writer.Write((byte)materials.Count);
                foreach (var pair in materials)
                {
                    Name(writer, pair.Key);
                    Material(writer, pair.Value);
                }
                writer.Write((byte)textures.Count);
                using (var pixels = new NativePixelBuffer(AppearanceCodec.MaxEdge * AppearanceCodec.MaxEdge * 4))
                    foreach (var pair in textures)
                    {
                        Cancel(cancelled);
                        int w, h;
                        AppearanceCodec.ReadPng(pair.Value, pixels, out w, out h);
                        Cancel(cancelled);
                        byte[] webp = AppearanceCodec.WebP(pixels, w, h);
                        Name(writer, pair.Key);
                        writer.Write((ushort)w);
                        writer.Write((ushort)h);
                        writer.Write(webp.Length);
                        writer.Write(webp);
                        Check(bytes.Length <= MaxSize);
                    }
                writer.Flush();
                Cancel(cancelled);
                Check(hash == source.Compute());
                return bytes.ToArray();
            }
        }

        internal static string Header(BinaryReader reader, string source, bool hat)
        {
            Check(reader.ReadInt32() == Magic && reader.ReadByte() == AppearanceSource.ResourceFormatVersion);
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
            Predicate<string> allowed, Func<bool> cancelled, out string body, bool validateOnly = false)
        {
            Check(bytes.Length <= MaxSize && expected == Digest(bytes));
            var raw = new RawResources();
            try
            {
                using (var stream = new MemoryStream(bytes, false))
                using (var reader = new BinaryReader(stream))
                {
                    body = Header(reader, source, hat != null);
                    int count = reader.ReadByte(), budget = 32 * 1024 * 1024;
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
                    // Preserve the 32 MiB geometry limit above. Charge full RGBA
                    // even for block cache hits so admission is device-independent.
                    budget += 32 * 1024 * 1024;
                    for (int i = 0; i < textures; i++)
                    {
                        Cancel(cancelled);
                        string name = Part(reader, hat, allowed, true);
                        int w = reader.ReadUInt16(), h = reader.ReadUInt16(), length = reader.ReadInt32();
                        Check(w > 0 && h > 0 && w <= AppearanceCodec.MaxEdge && h <= AppearanceCodec.MaxEdge && length > 0 &&
                            length <= stream.Length - stream.Position);
                        budget -= w*h*4;
                        Check(budget >= 0);
                        var input = new RawTexture { FromPackage = true };
                        raw.Textures.Add("t_" + name, input);
                        var texture = AppearanceTexture.Load(reader.ReadBytes(length), w, h, cancelled);
                        if (validateOnly) texture.Dispose();
                        else input.Cached = texture;
                    }
                    Check(stream.Position == stream.Length);
                    foreach (string part in raw.Meshes.Keys)
                        Check(Has(raw.Textures, "t_", part, hat != null) && Has(raw.Materials, "m_", part, hat != null));
                    Cancel(cancelled);
                    return raw;
                }
            }
            catch { raw.Dispose(); throw; }
        }
    }
}
