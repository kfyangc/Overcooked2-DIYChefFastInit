using System;
using System.Collections.Generic;
using System.Linq;
using ChefSteamProbe;

internal static class Tests
{
    const int Rate = 256 * 1024;

    static void Check(bool ok, string reason)
    {
        if (!ok) throw new Exception(reason);
    }

    sealed class Wire
    {
        public readonly List<string> Events = new List<string>();
        public readonly Queue<byte[]> Packets = new Queue<byte[]>();
        public int PayloadBytes;
        public bool Fail;

        public bool Send(byte[] buffer, int length)
        {
            if (Fail) return false;
            PayloadBytes += length - Transfer.Header;
            Packets.Enqueue(buffer.Take(length).ToArray());
            return true;
        }

        public void Deliver(Transfer target, double now)
        {
            while (Packets.Count != 0)
            {
                var data = Packets.Dequeue();
                target.Receive(data, data.Length, now);
            }
        }
    }

    sealed class Pair
    {
        public readonly Wire Forward = new Wire(), Back = new Wire();
        public readonly Transfer A, B;

        public Pair(ulong peer)
        {
            A = new Transfer(123456789012345, peer, Forward.Send, Forward.Events.Add);
            B = new Transfer(peer, 123456789012345, Back.Send, Back.Events.Add);
        }

        public void Step(double now)
        {
            Forward.Deliver(B, now);
            Back.Deliver(A, now);
            A.Tick(now);
            B.Tick(now);
        }
    }

    static void Sweep()
    {
        var pairs = new[] { new Pair(456), new Pair(457), new Pair(458) };
        var upload = new Upload();
        var links = pairs.Select(p => p.A).ToArray();
        foreach (var p in pairs) p.A.Start(true, 0);
        pairs[0].B.Start(false, 0);
        for (int frame = 1; frame < 6000 && links.Any(t => t.Sending); frame++)
        {
            double time = frame / 60.0;
            foreach (var pair in pairs) pair.Step(time);
            upload.Pump(links, time);
            pairs[0].B.SendChunk(time);
            Check(pairs.Sum(p => p.Forward.PayloadBytes) <= time * Rate + 1, "aggregate cap");
            if (frame == 180) Check(pairs.All(p => p.Forward.PayloadBytes > 100000), "starvation");
        }
        foreach (var p in pairs)
        {
            Check(!p.A.Sending && !p.B.Receiving, "incomplete");
            Check(p.A.Outgoing.State == Phase.Verified && p.A.Outgoing.Step == 6 &&
                p.A.Outgoing.Total == 2048 * 1024 && p.A.Outgoing.Seconds > 0, "sweep status");
            Check(p.B.Incoming.State == Phase.Verified && p.B.Incoming.Bytes == 2048 * 1024, "received status");
            Check(p.Forward.PayloadBytes == 3905 * 1024, "wrong total");
            Check(p.Forward.Events.Count(s => s.StartsWith("complete ")) == 6, "missing completion");
            Check(p.Back.Events.Count(s => s.StartsWith("verified ")) == 6, "missing verification");
        }
        Check(pairs[0].Back.Events.Count(s => s.StartsWith("complete ")) == 1, "reverse transfer");
        Console.WriteLine("PASS full sweep x3, simultaneous reverse, shared upload budget");
    }

    static void Faults()
    {
        var pair = new Pair(555);
        pair.A.Start(false, 0);
        pair.Forward.Packets.Clear();
        pair.Step(1.1);
        pair.Step(1.2);
        Check(pair.A.Pending == Transfer.Chunk, "hello retry");
        pair.A.SendChunk(1.3);
        byte[] packet = pair.Forward.Packets.Dequeue();
        var other = new Pair(556);
        other.B.Receive(packet, packet.Length, 1.4);
        Check(!other.B.Receiving, "stale session");
        pair.B.Receive(packet, packet.Length - 1, 1.4);
        pair.B.Receive(packet, 1, 1.4);
        Check(!pair.B.Receiving, "accepted truncated chunk");
        packet[packet.Length - 1] ^= 1;
        pair.B.Receive(packet, packet.Length, 1.4);
        Check(pair.B.Incoming.State == Phase.Corrupt, "corruption status");
        Check(pair.Back.Events.Any(s => s.StartsWith("corrupt")), "missed corruption");
        pair.A.Tick(22);
        Check(pair.A.Outgoing.State == Phase.Timeout, "tx timeout status");
        Check(!pair.A.Sending && pair.Forward.Events.Any(s => s.StartsWith("tx-timeout")), "tx timeout");
        pair.A.Start(false, 23);
        pair.Step(23.1);
        pair.A.SendChunk(23.2);
        pair.Step(23.3);
        Check(pair.B.Receiving, "restart");
        pair.B.Tick(44);
        Check(!pair.B.Receiving && pair.Back.Events.Any(s => s.StartsWith("rx-timeout")), "rx timeout");
        pair.A.Tick(44);
        pair.Forward.Fail = true;
        pair.A.Start(true, 45);
        Check(!pair.A.Sending && pair.A.Outgoing.State == Phase.Failed, "send failure");
        Console.WriteLine("PASS discovery retry, stale nonce, truncation, corruption, timeouts, restart, send failure");
    }

    static void Status()
    {
        var pair = new Pair(765);
        pair.A.Start(false, 0);
        Check(pair.A.Outgoing.State == Phase.Handshake, "pending handshake");
        pair.Step(0.1);
        for (int i = 1; i <= 32; ++i)
        {
            pair.A.SendChunk(0.1 + i * 0.01);
            Check(pair.A.Outgoing.Bytes == i * Transfer.Chunk, "sent progress");
        }
        Check(pair.A.Outgoing.State == Phase.Waiting, "100 percent must wait for ACK");
        pair.Forward.Deliver(pair.B, 0.5);
        Check(pair.B.Incoming.State == Phase.Verified && pair.A.Outgoing.State == Phase.Waiting, "directional verification");
        pair.Back.Deliver(pair.A, 0.6);
        Check(pair.A.Outgoing.State == Phase.Verified && pair.A.Outgoing.Seconds == 0.5, "confirmed status");
        pair.A.Start(true, 0.7);
        Check(pair.A.Outgoing.State == Phase.Handshake && pair.A.Outgoing.Bytes == 0 &&
            pair.A.Outgoing.Seconds == 0, "stale result");
        Console.WriteLine("PASS panel progress, final ACK, directional results and reset");
    }

    internal static void Main()
    {
        Status();
        Sweep();
        Faults();
    }
}

// Entry point expected by the shared x86 Mono test host.
namespace OC2DIYChef.Research
{
    public static class MonoCacheProbe
    {
        public static void Run()
        {
            Console.WriteLine("Runtime=" + Environment.Version + " pointerBytes=" + IntPtr.Size);
            if (IntPtr.Size != 4) throw new Exception("Expected x86");
            Tests.Main();
        }
    }
}
