using System;
using System.Globalization;

namespace ChefSteamProbe
{
    internal enum Phase { Idle, Handshake, Moving, Waiting, Verified, Timeout, Corrupt, Failed }

    // Separate directions so a simultaneous transfer cannot overwrite the other result.
    internal sealed class Progress
    {
        internal Phase State;
        internal int Bytes, Total, Step, Steps;
        internal double Seconds;

        internal void Reset(Phase phase, int total)
        {
            State = phase;
            Total = total;
            Bytes = Step = Steps = 0;
            Seconds = 0;
        }
    }

    // Reliable, ordered channel. Both room nonces change on each transport open.
    internal sealed class Transfer
    {
        internal delegate bool Send(byte[] bytes, int count);
        internal const int Chunk = 8192;
        internal const int Header = 36;
        internal const int MaxPacket = Chunk + Header;
        const uint Magic = 0x31504344; // DCP1
        const uint Hello = 1, Ready = 2, Data = 3, First = 4, Done = 5;
        static readonly int[] Full = { 1, 64, 256, 512, 1024, 2048 };
        static readonly int[] Quick = { 256 };

        readonly ulong local;
        internal readonly ulong Remote;
        internal readonly Progress Outgoing = new Progress(), Incoming = new Progress();
        readonly Send send;
        readonly Action<string> log;
        readonly byte[] output = new byte[MaxPacket];
        int[] plan;
        int index, sent, expected, received;
        uint next, tx, rx;
        double started, deadline, rxDeadline, retry;
        bool ready, first;

        internal Transfer(ulong local, ulong remote, Send send, Action<string> log)
        {
            this.local = local;
            Remote = remote;
            this.send = send;
            this.log = log;
        }

        internal bool Sending { get { return plan != null; } }
        internal bool Receiving { get { return expected > 0; } }
        internal int Pending
        {
            get { return Sending && ready ? Math.Min(Chunk, plan[index] * 1024 - sent) : 0; }
        }

        static void Put(byte[] b, int p, ulong n, int width)
        {
            for (int i = 0; i < width; i++, n >>= 8) b[p + i] = (byte)n;
        }

        static ulong Get(byte[] b, int p, int width)
        {
            ulong n = 0;
            for (int i = width - 1; i >= 0; --i) n = (n << 8) | b[p + i];
            return n;
        }

        // Generate and check one block at a time, without buffering the entire transfer.
        static bool Payload(byte[] b, int count, uint id, int offset, bool check)
        {
            uint state = 0x78f82d31u ^ id ^ (uint)offset;
            for (int i = Header; i < count; i++)
            {
                state = unchecked(state * 1664525 + 1013904223);
                byte value = (byte)(state >> 24);
                if (check && b[i] != value) return false;
                if (!check) b[i] = value;
            }
            return true;
        }

        bool Emit(uint kind, uint id, int size, int offset)
        {
            Put(output, 0, Magic, 4);
            Put(output, 4, local, 8);
            Put(output, 12, Remote, 8);
            Put(output, 20, id, 4);
            Put(output, 24, kind, 4);
            Put(output, 28, (uint)size, 4);
            Put(output, 32, (uint)offset, 4);
            int count = Header;
            if (kind == Data)
            {
                count += Math.Min(Chunk, size - offset);
                Payload(output, count, id, offset, false);
            }
            if (send(output, count)) return true;
            if (kind == Data || kind == Hello) Outgoing.State = Phase.Failed;
            else if (kind == Done) Incoming.State = Phase.Failed;
            log("send-failed kind=" + kind + " id=" + id);
            return false;
        }

        static string Ms(double seconds)
        {
            return (seconds * 1000).ToString("F1", CultureInfo.InvariantCulture);
        }

        internal void Start(bool full, double now)
        {
            if (Sending) return;
            plan = full ? Full : Quick;
            index = 0;
            Outgoing.Reset(Phase.Handshake, 0);
            tx = ++next;
            ready = false;
            sent = 0;
            retry = now + 1;
            started = now;
            deadline = now + 20;
            log("hello id=" + tx + " full=" + full);
            if (!Emit(Hello, tx, 0, 0)) plan = null;
        }

        internal void Tick(double now)
        {
            if (Sending && now >= deadline)
            {
                Outgoing.State = Phase.Timeout;
                log("tx-timeout id=" + tx + " ready=" + ready + " sent=" + sent);
                plan = null;
            }
            // The receiver can discover our lobby metadata just after the first packet.
            if (Sending && !ready && now >= retry)
            {
                retry = now + 2;
                if (!Emit(Hello, tx, 0, 0)) plan = null;
            }
            if (Receiving && now >= rxDeadline)
            {
                Incoming.State = Phase.Timeout;
                log("rx-timeout id=" + rx + " received=" + received);
                expected = 0;
            }
        }

        internal void SendChunk(double now)
        {
            int count = Pending;
            if (count == 0) return;
            if (!Emit(Data, tx, plan[index] * 1024, sent)) { plan = null; return; }
            sent += count;
            Outgoing.Bytes = sent;
            if (sent == Outgoing.Total) Outgoing.State = Phase.Waiting;
            deadline = now + 20;
        }

        void BeginSize(double now)
        {
            sent = 0;
            tx = ++next;
            first = false;
            Outgoing.Reset(Phase.Moving, plan[index] * 1024);
            Outgoing.Step = index + 1;
            Outgoing.Steps = plan.Length;
            started = now;
            deadline = now + 20;
            log("tx id=" + tx + " KiB=" + plan[index]);
        }

        internal void Receive(byte[] b, int count, double now)
        {
            if (count < Header || count > MaxPacket || count > b.Length || Get(b, 0, 4) != Magic ||
                Get(b, 4, 8) != Remote || Get(b, 12, 8) != local) return;
            uint id = (uint)Get(b, 20, 4), kind = (uint)Get(b, 24, 4);
            int size = (int)Get(b, 28, 4), offset = (int)Get(b, 32, 4);
            if (id == 0 || (kind != Data && (count != Header || offset != 0))) return;
            if (kind == Hello && size == 0)
            {
                Emit(Ready, id, 0, 0);
                return;
            }
            if (kind == Data)
            {
                if (size <= 0 || size % 1024 != 0 || Array.IndexOf(Full, size / 1024) < 0 ||
                    offset < 0 || offset >= size || count != Header + Math.Min(Chunk, size - offset)) return;
                if (offset == 0 && id > rx)
                {
                    rx = id;
                    expected = size;
                    received = 0;
                    Incoming.Reset(Phase.Moving, size);
                }
                if (id != rx || size != expected || offset != received) return;
                if (!Payload(b, count, id, offset, true))
                {
                    Incoming.State = Phase.Corrupt;
                    log("corrupt id=" + id + " offset=" + offset);
                    expected = 0;
                    return;
                }
                if (offset == 0) Emit(First, id, size, 0);
                received += count - Header;
                Incoming.Bytes = received;
                rxDeadline = now + 20;
                if (received == expected)
                {
                    Incoming.State = Phase.Verified;
                    log("verified id=" + id + " KiB=" + (size / 1024));
                    expected = 0;
                    Emit(Done, id, size, 0);
                }
                return;
            }
            if (!Sending || id != tx) return;
            if (kind == Ready && !ready && size == 0)
            {
                log("helloElapsedMs=" + Ms(now - started));
                ready = true;
                BeginSize(now);
                return;
            }
            if (!ready || size != plan[index] * 1024 || sent == 0) return;
            if (kind == First && !first)
            {
                first = true;
                log("firstAckMs=" + Ms(now - started) + " id=" + id);
            }
            if (kind == Done && first && sent == size)
            {
                double elapsed = Math.Max(0.000001, now - started);
                Outgoing.State = Phase.Verified;
                Outgoing.Seconds = elapsed;
                log("complete id=" + id + " KiB=" + plan[index] + " elapsedMs=" + Ms(elapsed) +
                    " KiBps=" + (plan[index] / elapsed).ToString("F1", CultureInfo.InvariantCulture));
                if (++index == plan.Length) plan = null;
                else BeginSize(now);
            }
        }
    }

    // One token bucket for all recipients on this machine.
    internal sealed class Upload
    {
        double credit, last;
        int cursor;

        internal void Pump(System.Collections.Generic.IList<Transfer> peers, double now)
        {
            credit = Math.Min(Transfer.Chunk * 2, credit + Math.Max(0, now - last) * 256 * 1024);
            last = now;
            int skipped = 0;
            while (skipped < peers.Count)
            {
                if (cursor >= peers.Count) cursor = 0;
                var peer = peers[cursor];
                int cost = peer.Pending;
                if (cost > credit) return;
                cursor++;
                if (cost == 0) { skipped++; continue; }
                credit -= cost;
                peer.SendChunk(now);
                skipped = 0;
            }
        }
    }
}
