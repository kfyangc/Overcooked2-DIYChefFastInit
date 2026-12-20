using System;
using System.IO;
using System.Collections.Generic;

namespace OC2DIYChef
{
    internal sealed class AppearanceSlot
    {
        internal byte Machine, Engagement, Split, Official;
        internal string Chef, SlotHat, ChefHat, DefaultHat;
        internal int Key { get { return Machine << 16 | Engagement << 8 | Split; } }
    }

    // Lobby metadata carries binary, length-bounded snapshots encoded as Base64.
    // No filenames, local resource numbers or peer-supplied hat names cross the wire.
    internal sealed class AppearanceSnapshot
    {
        internal const byte ProtocolV1 = 1;
        internal const byte ProtocolVersion = 2;
        internal byte Protocol = ProtocolVersion;
        internal ulong Session;
        internal uint Revision;
        internal readonly List<AppearanceSlot> Slots = new List<AppearanceSlot>();
        internal static readonly string[] Native = { "", "@default", "None", "Fancy", "Santa", "Baseballcap" };

        static void Write(BinaryWriter writer, string value)
        {
            int index = Array.IndexOf(Native, value);
            if (index >= 0) { writer.Write((byte)index); return; }
            var hash = Convert.FromBase64String(value);
            if (hash.Length != 32) throw new FormatException();
            writer.Write((byte)Native.Length);
            writer.Write(hash);
        }

        static string Read(BinaryReader reader)
        {
            int type = reader.ReadByte();
            if (type < Native.Length) return Native[type];
            if (type != Native.Length) throw new FormatException();
            var hash = reader.ReadBytes(32);
            if (hash.Length != 32) throw new FormatException();
            return Convert.ToBase64String(hash);
        }

        internal string Encode(byte version = ProtocolVersion)
        {
            using (var data = new MemoryStream())
            using (var writer = new BinaryWriter(data))
            {
                writer.Write(version);
                writer.Write(AppearanceSource.ResourceFormatVersion);
                writer.Write(Session);
                writer.Write(Revision);
                writer.Write((byte)Slots.Count);
                foreach (var slot in Slots)
                {
                    writer.Write(slot.Machine);
                    writer.Write(slot.Engagement);
                    writer.Write(slot.Split);
                    writer.Write(slot.Official);
                    Write(writer, slot.Chef);
                    Write(writer, slot.SlotHat);
                    Write(writer, slot.ChefHat);
                    Write(writer, slot.DefaultHat);
                }
                writer.Flush();
                return Convert.ToBase64String(data.ToArray());
            }
        }

        internal static AppearanceSnapshot Decode(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 768) return null;
            try
            {
                using (var data = new MemoryStream(Convert.FromBase64String(text)))
                using (var reader = new BinaryReader(data))
                {
                    byte version = reader.ReadByte();
                    if ((version != ProtocolV1 && version != ProtocolVersion) ||
                        reader.ReadByte() != AppearanceSource.ResourceFormatVersion) return null;
                    var result = new AppearanceSnapshot { Protocol = version, Session = reader.ReadUInt64(), Revision = reader.ReadUInt32() };
                    int count = reader.ReadByte();
                    if (count > 4 || result.Session == 0 || result.Revision == 0) return null;
                    for (int i = 0; i < count; i++)
                    {
                        var slot = new AppearanceSlot {
                            Machine = reader.ReadByte(), Engagement = reader.ReadByte(), Split = reader.ReadByte(),
                            Official = reader.ReadByte(), Chef = Read(reader), SlotHat = Read(reader),
                            ChefHat = Read(reader), DefaultHat = Read(reader)
                        };
                        if (slot.Machine >= 4 || slot.Engagement >= 4 || slot.Split >= 3 || slot.Official >= 127 ||
                            (slot.Chef != "" && slot.Chef.Length != 44) || result.Slots.Exists(x => x.Key == slot.Key))
                            return null;
                        result.Slots.Add(slot);
                    }
                    return data.Position == data.Length ? result : null;
                }
            }
            catch (FormatException) { return null; }
            catch (IOException) { return null; }
        }
    }

    internal sealed class PeerAppearance
    {
        internal AppearanceSnapshot Current { get; private set; }
        string last, lastV1;
        ulong session;
        uint revision;

        internal void Observe(string value, string v1 = null)
        {
            if (value == last && v1 == lastV1) return;
            last = value;
            lastV1 = v1;
            var incoming = AppearanceSnapshot.Decode(value);
            var fallback = AppearanceSnapshot.Decode(v1);
            // Steam updates member-data keys independently. Never roll back to a stale session.
            if (fallback != null && fallback.Protocol == AppearanceSnapshot.ProtocolV1 &&
                (incoming == null || fallback.Session > incoming.Session ||
                fallback.Session == incoming.Session && fallback.Revision > incoming.Revision))
                incoming = fallback;
            if (incoming == null) { Current = null; return; }
            // Session stamps increase on each successful Open, independently per member.
            if (incoming.Session < session || (incoming.Session == session &&
                (incoming.Revision < revision || incoming.Revision == revision && Current != null &&
                incoming.Protocol <= Current.Protocol))) return;
            session = incoming.Session;
            revision = incoming.Revision;
            Current = incoming;
        }
    }

    internal sealed class AppearancePublisher
    {
        readonly ulong session;
        uint revision;
        internal AppearanceSnapshot Current { get; private set; }
        string published, candidate;
        double due;
        internal AppearancePublisher(ulong session) { this.session = session; }

        internal string Update(AppearanceSnapshot snapshot, bool editing, double now)
        {
            if (editing || snapshot == null) { candidate = null; return null; }
            snapshot.Session = session;
            snapshot.Revision = revision;
            string value = snapshot.Encode();
            if (value == published) { candidate = null; return null; }
            if (candidate != value) { candidate = value; due = now + (revision == 0 ? 0 : 0.25); }
            if (now < due) return null;
            candidate = null;
            snapshot.Revision = ++revision;
            Current = snapshot;
            return published = snapshot.Encode();
        }
    }
}
