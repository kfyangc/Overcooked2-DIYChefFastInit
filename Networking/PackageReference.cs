using System;
using System.IO;
using System.Collections.Generic;

namespace OC2DIYChef
{
    // Kept in a second member-data value so a full four-slot declaration never
    // needs more than 768 Base64 characters per value.
    internal sealed class PackageReference
    {
        internal readonly string Source, Hash;
        internal readonly bool Hat;
        internal readonly ulong Owner;
        internal PackageReference(string source, string hash, bool hat, ulong owner)
        { Source = source; Hash = hash; Hat = hat; Owner = owner; }

        internal static IEnumerable<PackageReference> Sources(AppearanceSnapshot snapshot)
        {
            foreach (var slot in snapshot.Slots)
            {
                if (slot.Chef.Length == 44) yield return new PackageReference(slot.Chef, null, false, 0);
                foreach (var hat in new[] { slot.SlotHat, slot.ChefHat, slot.DefaultHat })
                    if (hat.Length == 44) yield return new PackageReference(hat, null, true, 0);
            }
        }

        internal static string Encode(AppearanceSnapshot snapshot, Func<string, string> lookup)
        {
            return Encode(snapshot, (source, hat) => lookup(source));
        }

        internal static string Encode(AppearanceSnapshot snapshot, Func<string, bool, string> lookup)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(snapshot.Session);
                writer.Write(snapshot.Revision);
                foreach (var item in Sources(snapshot))
                {
                    string hash = lookup(item.Source, item.Hat);
                    writer.Write(hash == null ? new byte[32] : Convert.FromBase64String(hash));
                }
                writer.Flush();
                return Convert.ToBase64String(stream.ToArray());
            }
        }

        internal static Dictionary<string, PackageReference> Decode(ulong owner, AppearanceSnapshot snapshot, string text)
        {
            var result = new Dictionary<string, PackageReference>();
            if (snapshot == null || string.IsNullOrEmpty(text) || text.Length > 700) return result;
            try
            {
                using (var data = new MemoryStream(Convert.FromBase64String(text)))
                using (var reader = new BinaryReader(data))
                {
                    if (reader.ReadUInt64() != snapshot.Session || reader.ReadUInt32() != snapshot.Revision) return result;
                    foreach (var item in Sources(snapshot))
                    {
                        byte[] digest = reader.ReadBytes(32);
                        if (digest.Length != 32) throw new FormatException();
                        if (Array.TrueForAll(digest, b => b == 0)) continue;
                        string hash = Convert.ToBase64String(digest);
                        PackageReference previous;
                        if (result.TryGetValue(item.Source, out previous) && previous.Hash != hash) throw new FormatException();
                        result[item.Source] = new PackageReference(item.Source, hash, item.Hat, owner);
                    }
                    if (data.Position != data.Length) result.Clear();
                }
            }
            catch (FormatException) { result.Clear(); }
            catch (IOException) { result.Clear(); }
            return result;
        }
    }
}
