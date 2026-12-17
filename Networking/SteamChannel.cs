using System;
using System.Collections.Generic;
using Steamworks;

namespace OC2DIYChef
{
    internal sealed class SteamChannel
    {
        const int Channel = 24176;
        readonly byte[] buffer = new byte[RoomTransfer.Packet];
        internal readonly RoomTransfer Transfer;
        double next, previous;
        bool backedUp;

        internal SteamChannel(ulong session, int kib)
        {
            Transfer = new RoomTransfer(session, kib, Send, DIYChefPlugin.Log);
        }

        static bool Send(ulong id, byte[] bytes, int length)
        {
            return SteamNetworking.SendP2PPacket(new CSteamID(id), bytes, (uint)length,
                EP2PSend.k_EP2PSendReliable, Channel);
        }

        internal void Pump(double now, IEnumerable<ulong> members)
        {
            uint length;
            for (int i = 0; i < 16 && SteamNetworking.IsP2PPacketAvailable(out length, Channel); i++)
            {
                CSteamID peer;
                if (!SteamNetworking.ReadP2PPacket(buffer, (uint)buffer.Length, out length, out peer, Channel)) break;
                if (length <= buffer.Length) Transfer.Receive(peer.m_SteamID, buffer, (int)length, now);
            }
            if (now >= next)
            {
                next = now + 0.25;
                backedUp = false;
                foreach (ulong member in members)
                {
                    P2PSessionState_t state;
                    if (SteamNetworking.GetP2PSessionState(new CSteamID(member), out state) && state.m_nBytesQueuedForSend > 131072)
                        backedUp = true;
                }
            }
            Transfer.Tick(now, backedUp || now - previous > 0.08);
            previous = now;
        }
    }
}
