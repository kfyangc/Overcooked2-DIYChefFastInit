using System;
using System.Collections.Generic;
using System.Text;
using BitStream;
using OC2DIYChef;
using OC2DIYChef.Extension;
using Team17.Online.Multiplayer.Messaging;

static class LegacyMessageCompatRegression
{
    static int Main()
    {
        TestLegacyV24HatPacketDoesNotCorruptFollowupReliableMessages();
        TestLegacyType67PacketWithArbitraryFutureOrTruncatedPayloadDoesNotCorruptBatch();
        TestLegacyTypesAreConsumedWithoutReadingThePayload();
        TestReadByteAheadDoesNotThrowAfterSkipPastLength();
        Console.WriteLine("PASS LegacyMessageCompatRegression");
        return 0;
    }

    static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception("ASSERTION FAILED: " + message);
    }

    static byte[] BuildBatch(params byte[][] messages)
    {
        var batch = new List<byte>();
        // 3-byte TechHeader + SequenceNumber prefix (matches MessageBatcher)
        batch.Add(0); batch.Add(0); batch.Add(1);
        for (int i = 0; i < messages.Length; i++)
        {
            batch.Add((byte)(messages[i].Length + 1));
            batch.AddRange(messages[i]);
        }
        return batch.ToArray();
    }

    // Faithful mirror of PeerBase.HandleReceivedBatchMessage
    static List<Message> DispatchBatch(byte[] batch)
    {
        var received = new List<Message>();
        var reader = new BitStreamReader(batch);
        reader.ReadByte(8);
        reader.ReadUInt32(16);
        int size = batch.Length;
        int iterations = 0;
        while (reader.CurrentIndex + 1 < size)
        {
            if (++iterations > 64)
                throw new Exception("INFINITE LOOP in PeerBase.HandleReceivedBatchMessage (EndOfStream reached after over-read!)");
            reader.AdvanceToNextByteBoundary();
            int currentIndex = reader.CurrentIndex;
            int num = (int)reader.ReadUInt32(8);
            int num2 = currentIndex + num;
            var msg = new Message();
            if (msg.Deserialise(reader))
            {
                received.Add(msg);
            }
            if (reader.CurrentIndex != num2)
            {
                reader.SkipToByteIndex(num2 + 1);
            }
        }
        return received;
    }

    static byte[] BuildLegacyV24PlayerHatPacket(string hatName)
    {
        // Pre-v2.5.0 PlayerHatMessage wire format: Type=68, ServerSnapshot(1b), count(3b),
        // ChefAvatarMessage(32b), and ONLY ONE string (Hats[0]) - no ChefHats/DefaultHats.
        var w = new BitStreamWriter();
        w.Write((byte)PlayerHatNetwork.Type, 8);
        w.Write(false);
        w.Write(1, 3);
        w.Write(127, 8); w.Write(2, 8); w.Write(0, 8); w.Write(0, 8);
        var bytes = Encoding.UTF8.GetBytes(hatName);
        w.Write((byte)bytes.Length, 8);
        foreach (byte b in bytes) w.Write(b, 8);
        return w.ToArray();
    }

    static byte[] BuildVanillaGameState(byte state)
    {
        var w = new BitStreamWriter();
        w.Write((byte)MessageType.GameState, 8);
        w.Write(state, 8);
        return w.ToArray();
    }

    static byte[] BuildVanillaUsersChanged(byte tag)
    {
        var w = new BitStreamWriter();
        w.Write((byte)MessageType.UsersChanged, 8);
        w.Write(tag, 8);
        return w.ToArray();
    }

    // Reproduces the exact cross-version room-join failure:
    // Old client/host sends pre-2.5.0 1-string Type 68 batched with vanilla UsersChanged + GameState.
    // The old OnlinePatch over-read 3 strings, exhausting _bufferLengthInBits or throwing,
    // which silently dropped the subsequent reliable vanilla join messages.
    static void TestLegacyV24HatPacketDoesNotCorruptFollowupReliableMessages()
    {
        var batch = BuildBatch(
            BuildLegacyV24PlayerHatPacket("Santa"),
            BuildVanillaUsersChanged(3),
            BuildVanillaGameState(7)
        );

        var received = DispatchBatch(batch);
        Assert(received.Count == 2,
            "Expected 2 vanilla reliable messages after skipping legacy Type 68, got " + received.Count);
        Assert(received[0].Type == MessageType.UsersChanged && ((UsersChangedMessage)received[0].Payload).Tag == 3,
            "UsersChanged message following legacy Type 68 must decode intact");
        Assert(received[1].Type == MessageType.GameState && ((GameStateMessage)received[1].Payload).State == 7,
            "GameState message following legacy Type 68 must decode intact");
    }

    static void TestLegacyType67PacketWithArbitraryFutureOrTruncatedPayloadDoesNotCorruptBatch()
    {
        // Truncated or custom-fork Type 67 payload followed by vanilla reliable messages.
        var weird67 = new byte[] { (byte)DIYChefCustomisation.diyChefMessageType, 0xFF, 0xAA };
        var batch = BuildBatch(
            weird67,
            BuildVanillaUsersChanged(4),
            BuildVanillaGameState(9)
        );

        var received = DispatchBatch(batch);
        Assert(received.Count == 2,
            "Expected 2 vanilla reliable messages after skipping legacy Type 67, got " + received.Count);
        Assert(received[0].Type == MessageType.UsersChanged && ((UsersChangedMessage)received[0].Payload).Tag == 4,
            "UsersChanged following legacy Type 67 must decode intact");
        Assert(received[1].Type == MessageType.GameState && ((GameStateMessage)received[1].Payload).State == 9,
            "GameState following legacy Type 67 must decode intact");
    }

    static void TestLegacyTypesAreConsumedWithoutReadingThePayload()
    {
        foreach (byte type in new byte[] { 67, 68 })
        {
            var reader = new BitStreamReader(new byte[] { type, 0xAB, 0xCD });
            var message = new Message { Payload = new GameStateMessage() };
            bool runOriginal = true, result = true;
            Assert(!OnlinePatch.MessageDeserialisePatch(reader, message, ref result, ref runOriginal) &&
                !result && (byte)message.Type == type && message.Payload == null && reader.ReadByte(8) == 0xAB,
                "legacy packets must consume only their type byte");
            Assert(!OnlinePatch.MailboxOnMessageReceivedPrefix((MessageType)type, null),
                "legacy messages must not enter the game mailbox");
        }
        Assert(OnlinePatch.MailboxOnMessageReceivedPrefix(MessageType.GameState, null),
            "ordinary messages must reach the game mailbox");
    }

    static void TestReadByteAheadDoesNotThrowAfterSkipPastLength()
    {
        var reader = new BitStreamReader(new byte[] { 68, 1, 2 });
        reader.SkipToByteIndex(3); // _bufferLengthInBits is still 24, but _byteArrayIndex == Length.
        byte peek = reader.ReadByteAhead(8);
        Assert(peek == 0, "ReadByteAhead past end of backing array must return 0 without throwing");
    }
}
