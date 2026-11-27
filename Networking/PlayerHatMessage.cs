using BitStream;
using System;
using System.Text;
using Team17.Online;
using Team17.Online.Multiplayer.Messaging;

namespace OC2DIYChef
{
    // Separate from the original DIY chef packet, whose layout remains unchanged.
    // Each user carries the slot override plus the sender's prefer.txt resolutions
    // for their current and default chef.
    public sealed class PlayerHatMessage : Serialisable
    {
        public bool ServerSnapshot;
        public ChefAvatarMessage[] Users = new ChefAvatarMessage[0];
        public string[] Hats = new string[0];
        public string[] ChefHats = new string[0];
        public string[] DefaultHats = new string[0];

        static string Field(string[] values, int index)
        {
            return values != null && index < values.Length ? values[index] : "";
        }

        static void WriteString(BitStreamWriter writer, string value)
        {
            var bytes = Encoding.UTF8.GetBytes(value ?? "");
            if (bytes.Length > 255) throw new InvalidOperationException("Hat name exceeds 255 UTF-8 bytes");
            writer.Write((byte)bytes.Length, 8);
            foreach (byte encoded in bytes) writer.Write(encoded, 8);
        }

        static string ReadString(BitStreamReader reader)
        {
            var bytes = new byte[reader.ReadByte(8)];
            for (int n = 0; n < bytes.Length; n++) bytes[n] = reader.ReadByte(8);
            return Encoding.UTF8.GetString(bytes);
        }

        public void Serialise(BitStreamWriter writer)
        {
            writer.Write(ServerSnapshot);
            writer.Write((byte)Users.Length, 3);
            for (int i = 0; i < Users.Length; i++)
            {
                Users[i].Serialise(writer);
                WriteString(writer, Field(Hats, i));
                WriteString(writer, Field(ChefHats, i));
                WriteString(writer, Field(DefaultHats, i));
            }
        }

        public bool Deserialise(BitStreamReader reader)
        {
            ServerSnapshot = reader.ReadBit();
            int count = reader.ReadByte(3);
            if (count > 4) return false;
            Users = new ChefAvatarMessage[count];
            Hats = new string[count]; ChefHats = new string[count]; DefaultHats = new string[count];
            for (int i = 0; i < count; i++)
            {
                Users[i] = new ChefAvatarMessage();
                Users[i].Deserialise(reader);
                Hats[i] = ReadString(reader);
                ChefHats[i] = ReadString(reader);
                DefaultHats[i] = ReadString(reader);
            }
            return true;
        }
    }

}
