using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityEngine { }

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class HarmonyPrefixAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class HarmonyPatchAttribute : Attribute
    {
        public HarmonyPatchAttribute(Type type, string methodName) { }
    }

    public sealed class HarmonyMethod
    {
        public HarmonyMethod(MethodInfo method) { }
    }

    public sealed class Harmony
    {
        public void PatchAll(Type type) { }
        public void Patch(MethodInfo original, HarmonyMethod prefix, HarmonyMethod postfix) { }
    }

    public static class AccessTools
    {
        public static FieldInfo Field(Type type, string name)
        {
            return type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        }

        public static MethodInfo Method(string name) { return null; }
    }
}

namespace BitStream
{
    public sealed class BitStreamWriter
    {
        readonly List<byte> bytes = new List<byte>();
        byte current;
        int bitCount;

        public void Write(bool value) { Write((byte)(value ? 1 : 0), 1); }

        public void Write(byte value, int countOfBits)
        {
            for (int i = countOfBits - 1; i >= 0; i--)
            {
                current = (byte)((current << 1) | ((value >> i) & 1));
                bitCount++;
                if (bitCount == 8)
                {
                    bytes.Add(current);
                    current = 0;
                    bitCount = 0;
                }
            }
        }

        public byte[] ToArray()
        {
            var result = new List<byte>(bytes);
            if (bitCount > 0) result.Add((byte)(current << (8 - bitCount)));
            return result.ToArray();
        }
    }

    // Faithful mirror of Assembly-CSharp's BitStreamReader (including SkipToByteIndex not restoring _bufferLengthInBits).
    public sealed class BitStreamReader
    {
        private byte[] _byteArray;
        private uint _bufferLengthInBits;
        private int _byteArrayIndex;
        private byte _partialByte;
        private int _cbitsInPartialByte;

        public bool EndOfStream { get { return 0 == _bufferLengthInBits; } }
        public int CurrentIndex { get { return _byteArrayIndex - 1; } }

        public BitStreamReader(byte[] buffer)
        {
            _byteArray = buffer;
            _bufferLengthInBits = (uint)(buffer.Length * 8);
        }

        public void AdvanceToNextByteBoundary()
        {
            if (_cbitsInPartialByte > 0)
            {
                _cbitsInPartialByte = 0;
                _partialByte = 0;
            }
        }

        public void SkipToByteIndex(int index)
        {
            _byteArrayIndex = index;
            AdvanceToNextByteBoundary();
        }

        public uint ReadUInt32(int countOfBits)
        {
            if (countOfBits > 32 || countOfBits <= 0) return 0u;
            uint num = 0u;
            while (countOfBits > 0)
            {
                int chunk = countOfBits < 8 ? countOfBits : 8;
                num <<= chunk;
                num |= ReadByte(chunk);
                countOfBits -= chunk;
            }
            return num;
        }

        public byte ReadByte(int countOfBits)
        {
            if (EndOfStream) return 0;
            if (countOfBits > 8 || countOfBits <= 0) return 0;
            if (countOfBits > _bufferLengthInBits) return 0;
            _bufferLengthInBits -= (uint)countOfBits;
            byte b = 0;
            if (_cbitsInPartialByte >= countOfBits)
            {
                int shift = 8 - countOfBits;
                b = (byte)(_partialByte >> shift);
                _partialByte = (byte)(_partialByte << countOfBits);
                _cbitsInPartialByte -= countOfBits;
            }
            else
            {
                byte b2 = _byteArray[_byteArrayIndex];
                _byteArrayIndex++;
                int shift = 8 - countOfBits;
                b = (byte)(_partialByte >> shift);
                int shift2 = Math.Abs(countOfBits - _cbitsInPartialByte - 8);
                b |= (byte)(b2 >> shift2);
                _partialByte = (byte)(b2 << (countOfBits - _cbitsInPartialByte));
                _cbitsInPartialByte = 8 - (countOfBits - _cbitsInPartialByte);
            }
            return b;
        }
    }
}

namespace Team17.Online
{
    public sealed class User { public bool IsLocal; }
}

namespace Team17.Online.Multiplayer
{
    public sealed class Client { }
}

namespace Team17.Online.Multiplayer.Messaging
{
    public enum MessageType : byte
    {
        Example = 0,
        UsersChanged = 12,
        GameState = 15,
        COUNT = 67
    }

    public interface Serialisable
    {
        void Serialise(BitStream.BitStreamWriter writer);
        bool Deserialise(BitStream.BitStreamReader reader);
    }

    public sealed class UsersChangedMessage : Serialisable
    {
        public byte Tag;
        public void Serialise(BitStream.BitStreamWriter writer) { writer.Write(Tag, 8); }
        public bool Deserialise(BitStream.BitStreamReader reader) { Tag = reader.ReadByte(8); return true; }
    }

    public sealed class GameStateMessage : Serialisable
    {
        public byte State;
        public void Serialise(BitStream.BitStreamWriter writer) { writer.Write(State, 8); }
        public bool Deserialise(BitStream.BitStreamReader reader) { State = reader.ReadByte(8); return true; }
    }

    public sealed class Message : Serialisable
    {
        public MessageType Type;
        public Serialisable Payload;

        public void Serialise(BitStream.BitStreamWriter writer)
        {
            writer.Write((byte)Type, 8);
            Payload.Serialise(writer);
        }

        public bool Deserialise(BitStream.BitStreamReader reader)
        {
            bool runOriginal = true;
            bool result = false;
            if (!OC2DIYChef.OnlinePatch.MessageDeserialisePatch(reader, this, ref result, ref runOriginal))
                return result;
            Type = (MessageType)reader.ReadByte(8);
            if (Type == MessageType.UsersChanged)
            {
                Payload = new UsersChangedMessage();
                return Payload.Deserialise(reader);
            }
            if (Type == MessageType.GameState)
            {
                Payload = new GameStateMessage();
                return Payload.Deserialise(reader);
            }
            return false;
        }
    }
}

public sealed class NetworkMessageTracker { }

namespace OC2DIYChef
{
    internal static class SteamAppearance
    {
        internal static void RequestUpdate() { }
    }

    public static class DIYChefCustomisation
    {
        public const Team17.Online.Multiplayer.Messaging.MessageType diyChefMessageType =
            (Team17.Online.Multiplayer.Messaging.MessageType)67;
        public static Team17.Online.Multiplayer.Client localClient;
    }
}
