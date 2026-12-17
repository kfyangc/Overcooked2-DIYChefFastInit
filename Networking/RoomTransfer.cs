using System;
using System.Collections.Generic;

namespace OC2DIYChef
{
    // All peers use one reliable Steam channel. A Want is only a probe. An Offer
    // never starts an upload until the receiver picks a single peer with Get.
    internal sealed class RoomTransfer
    {
        internal const int Chunk = 8192, Header = 64, Packet = Header + Chunk;
        const byte Want = 1, Offer = 2, Get = 3, Data = 4, Ack = 5, Cancel = 6;
        const uint Magic = 0x31534643;
        readonly ulong session;
        readonly Func<ulong, byte[], int, bool> send;
        readonly Action<string> log;
        readonly byte[] frame = new byte[Packet];
        readonly Dictionary<ulong, ulong> members = new Dictionary<ulong, ulong>();
        readonly Dictionary<ulong, Upload> uploads = new Dictionary<ulong, Upload>();
        readonly Dictionary<string, byte[]> available = new Dictionary<string, byte[]>();
        readonly HashSet<string> required = new HashSet<string>();
        readonly HashSet<string> shareable = new HashSet<string>();
        readonly Dictionary<ulong, double> failed = new Dictionary<ulong, double>();
        readonly int ceiling;
        double last, credit, rate;
        int cursor;
        uint sequence;
        sealed class Upload
        {
            internal string Hash;
            internal uint Id;
            internal int Offset;
            internal double Until;
        }

        internal string Pending { get; private set; }
        internal int Uploads { get { return uploads.Count; } }
        internal int Received { get { return offset; } }
        internal ulong Provider { get { return provider; } }
        internal long SentBytes;
        internal Action<string, byte[]> Completed { get; set; }
        ulong origin, provider;
        double started, retry, deadline;
        byte[] incoming;
        int offset;

        internal RoomTransfer(ulong session, int kib, Func<ulong, byte[], int, bool> send, Action<string> log)
        {
            this.session = session;
            this.send = send;
            this.log = log;
            ceiling = Math.Min(8192, Math.Max(32, kib)) * 1024;
            rate = Math.Min(512 * 1024, ceiling);
        }

        internal void Room(Dictionary<ulong, ulong> current, IEnumerable<string> hashes, IEnumerable<string> shareableHashes = null)
        {
            required.Clear();
            foreach (var hash in hashes) required.Add(hash);
            shareable.Clear();
            if (shareableHashes == null)
            {
                foreach (var hash in required) shareable.Add(hash);
            }
            else
            {
                foreach (var hash in shareableHashes)
                    if (required.Contains(hash)) shareable.Add(hash);
            }
            foreach (string hash in new List<string>(available.Keys))
                if (!shareable.Contains(hash)) available.Remove(hash);
            foreach (ulong peer in new List<ulong>(members.Keys))
            {
                ulong nonce;
                if (!current.TryGetValue(peer, out nonce) || nonce != members[peer])
                {
                    uploads.Remove(peer);
                    failed.Remove(peer);
                    if (provider == peer) ResetDownload();
                }
            }
            members.Clear();
            foreach (var pair in current) members.Add(pair.Key, pair.Value);
            foreach (ulong peer in new List<ulong>(uploads.Keys))
            {
                var upload = uploads[peer];
                if (!shareable.Contains(upload.Hash))
                {
                    Emit(peer, Cancel, upload.Id, upload.Hash);
                    uploads.Remove(peer);
                }
            }
            if (Pending != null && !required.Contains(Pending)) Stop();
        }

        internal void Provide(string hash, byte[] verified)
        {
            if (shareable.Contains(hash) && verified.Length > 0 && verified.Length <= AppearancePackage.MaxSize)
                available[hash] = verified;
        }

        internal void Request(string hash, ulong owner, double now)
        {
            if (Pending != null || !required.Contains(hash) || available.ContainsKey(hash)) return;
            Pending = hash;
            origin = owner;
            started = retry = now;
            failed.Clear();
            ResetDownload();
        }

        void ResetDownload()
        {
            ++sequence;
            incoming = null;
            provider = 0;
            offset = 0;
            retry = 0;
        }

        internal void Stop()
        {
            if (provider != 0) Emit(provider, Cancel, sequence, Pending);
            ResetDownload();
            Pending = null;
        }

        static void Put(byte[] bytes, int pos, ulong value, int size)
        {
            for (int i = 0; i < size; i++, value >>= 8) bytes[pos+i] = (byte)value;
        }

        static ulong Number(byte[] bytes, int pos, int size)
        {
            ulong value = 0;
            for (int i = size-1; i >= 0; i--) value = (value << 8) | bytes[pos+i];
            return value;
        }

        bool Emit(ulong peer, byte type, uint id, string hash, int size = 0, int position = 0, int payload = 0)
        {
            ulong nonce;
            if (!members.TryGetValue(peer, out nonce)) return false;
            Put(frame, 0, Magic, 4);
            Put(frame, 4, session, 8);
            Put(frame, 12, nonce, 8);
            Put(frame, 20, id, 4);
            // 24 bits cover every supported package, up to 8 MiB.
            frame[24] = type;
            Put(frame, 25, (uint)size, 3);
            Put(frame, 28, (uint)position, 4);
            Buffer.BlockCopy(Convert.FromBase64String(hash), 0, frame, 32, 32);
            return send(peer, frame, Header + payload);
        }

        internal void Receive(ulong peer, byte[] packet, int length, double now)
        {
            ulong nonce;
            if (length < Header || length > Packet || length > packet.Length ||
                !members.TryGetValue(peer, out nonce) || Number(packet, 0, 4) != Magic ||
                Number(packet, 4, 8) != nonce || Number(packet, 12, 8) != session) return;
            string hash = Convert.ToBase64String(packet, 32, 32);
            if (!required.Contains(hash)) return;
            uint id = (uint)Number(packet, 20, 4);
            int type = packet[24], size = (int)Number(packet, 25, 3), position = (int)Number(packet, 28, 4);
            if (type != Data && length != Header) return;
            byte[] bytes;
            Upload upload;
            switch (type)
            {
                case Want:
                    if (available.TryGetValue(hash, out bytes) && !uploads.ContainsKey(peer))
                        Emit(peer, Offer, id, hash, bytes.Length);
                    break;
                case Offer:
                    if (provider != 0 || hash != Pending || id != sequence || size < 1 || size > AppearancePackage.MaxSize) return;
                    if (!Emit(peer, Get, id, hash)) return;
                    log("package=" + hash.Substring(0, 8) + " provider=" + (peer == origin ? "owner" : "peer") +
                        " handshakeMs=" + ((now-started)*1000).ToString("F0") + " bytes=" + size);
                    provider = peer;
                    incoming = new byte[size];
                    deadline = now + 12;
                    break;
                case Get:
                    if (uploads.Count >= 3 || uploads.ContainsKey(peer) || !available.ContainsKey(hash)) return;
                    uploads[peer] = new Upload { Hash = hash, Id = id, Until = now + 15 };
                    break;
                case Data:
                    if (peer != provider || id != sequence || hash != Pending || incoming == null ||
                        size != incoming.Length || position != offset ||
                        length - Header != Math.Min(Chunk, size-offset)) return;
                    Buffer.BlockCopy(packet, Header, incoming, offset, length-Header);
                    offset += length-Header;
                    deadline = now + 12;
                    if (offset != size) return;
                    if (AppearancePackage.Digest(incoming) != hash)
                    {
                        Fail(now, "checksum");
                        return;
                    }
                    log("package=" + hash.Substring(0, 8) + " verified bytes=" + size +
                        " elapsedMs=" + ((now-started)*1000).ToString("F0"));
                    Emit(provider, Ack, sequence, Pending);
                    var result = incoming;
                    ResetDownload();
                    Pending = null;
                    Completed(hash, result);
                    break;
                case Ack:
                case Cancel:
                    if (uploads.TryGetValue(peer, out upload) && upload.Id == id && upload.Hash == hash &&
                        (type == Cancel || upload.Offset == available[hash].Length)) uploads.Remove(peer);
                    break;
            }
        }

        void Fail(double now, string reason)
        {
            log("download " + reason);
            failed[provider] = now + 8;
            Emit(provider, Cancel, sequence, Pending);
            ResetDownload();
        }

        internal void Tick(double now, bool congested)
        {
            if (Pending != null)
            {
                if (provider != 0 && now >= deadline) Fail(now, "data timeout");
                if (provider == 0 && now - started > 35) { log("handshake timeout"); Stop(); }
                if (Pending != null && provider == 0 && now >= retry)
                {
                    retry = now + 1;
                    foreach (ulong peer in members.Keys)
                    {
                        double until;
                        if (failed.TryGetValue(peer, out until) && now < until) continue;
                        if (peer == origin || now - started >= 2) Emit(peer, Want, sequence, Pending);
                    }
                }
            }

            double delta = Math.Max(0, Math.Min(0.25, now-last));
            last = now;
            if (congested) rate = Math.Min(ceiling, Math.Max(32768, rate * 0.8));
            else rate = Math.Min(ceiling, rate + delta*65536);
            credit = Math.Min(4*Chunk, credit + delta*rate);
            if (uploads.Count == 0) return;
            var ids = new List<ulong>(uploads.Keys);
            for (int i = 0; i < ids.Count; i++)
            {
                ulong peer = ids[(cursor+i) % ids.Count];
                var upload = uploads[peer];
                byte[] bytes = available[upload.Hash];
                if (now >= upload.Until)
                {
                    log(upload.Offset == bytes.Length ? "ack timeout" : "upload timeout");
                    uploads.Remove(peer);
                    continue;
                }
                int count = Math.Min(Chunk, bytes.Length-upload.Offset);
                if (count <= 0 || congested || credit < count + Header) continue;
                Buffer.BlockCopy(bytes, upload.Offset, frame, Header, count);
                if (!Emit(peer, Data, upload.Id, upload.Hash, bytes.Length, upload.Offset, count)) continue;
                credit -= count + Header;
                upload.Offset += count;
                SentBytes += count + Header;
                upload.Until = now + 15;
            }
            cursor = (cursor+1) % ids.Count;
        }
    }
}
