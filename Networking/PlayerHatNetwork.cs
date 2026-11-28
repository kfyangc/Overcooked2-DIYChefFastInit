using System;
using Team17.Online;
using Team17.Online.Multiplayer.Messaging;

namespace OC2DIYChef
{
    internal static class PlayerHatNetwork
    {
        internal const MessageType Type = (MessageType)68;

        internal static void Send(User user)
        {
            if (DIYChefCustomisation.localClient == null) return;
            var hats = PlayerHats.Compose(user);
            var identity = new ChefAvatarMessage();
            identity.Initialise(127U, user.Machine, user.Engagement, user.Split);
            DIYChefCustomisation.localClient.SendMessageToServer(Type, new PlayerHatMessage {
                Users = new[] { identity },
                Hats = new[] { hats.Slot }, ChefHats = new[] { hats.Chef }, DefaultHats = new[] { hats.Default } }, true);
        }

        internal static void Broadcast()
        {
            if (DIYChefCustomisation.localServer == null) return;
            var users = ServerUserSystem.m_Users;
            int count = Math.Min(4, users.Count);
            var packet = new PlayerHatMessage { ServerSnapshot = true,
                Users = new ChefAvatarMessage[count], Hats = new string[count],
                ChefHats = new string[count], DefaultHats = new string[count] };
            for (int i = 0; i < count; i++)
            {
                var user = users._items[i];
                var hats = PlayerHats.Compose(user);
                packet.Users[i] = new ChefAvatarMessage();
                packet.Users[i].Initialise(127U, user.Machine, user.Engagement, user.Split);
                packet.Hats[i] = hats.Slot;
                packet.ChefHats[i] = hats.Chef;
                packet.DefaultHats[i] = hats.Default;
            }
            DIYChefCustomisation.localServer.BroadcastMessageToAll(Type, packet, true);
        }

        // Prefer.txt hot reloads and default-chef changes happen outside the hat menu:
        // re-report local resolutions so peers keep rendering the intended hat.
        internal static void Refresh()
        {
            if (DIYChefCustomisation.localServer != null) { Broadcast(); return; }
            if (DIYChefCustomisation.localClient == null) return;
            var users = ClientUserSystem.m_Users;
            for (int i = 0; i < users.Count; i++)
                if (users._items[i].IsLocal) Send(users._items[i]);
        }

        internal static void Receive(PlayerHatMessage packet)
        {
            var users = packet.ServerSnapshot ? ClientUserSystem.m_Users : ServerUserSystem.m_Users;
            if (!packet.ServerSnapshot && DIYChefCustomisation.localServer == null) return;
            if (packet.ServerSnapshot && DIYChefCustomisation.localServer != null) return;
            for (int i = 0; i < packet.Users.Length; i++)
            {
                var identity = packet.Users[i];
                if (packet.ServerSnapshot)
                {
                    PlayerHats.Receive(identity.m_Machine, identity.m_EngagementSlot, identity.m_Split,
                        packet.Hats[i], packet.ChefHats[i], packet.DefaultHats[i]);
                    continue;
                }
                var user = UserSystemUtils.FindUser(users, null, identity.m_Machine,
                    identity.m_EngagementSlot, TeamID.Count, identity.m_Split);
                if (user != null && !user.IsLocal)
                    PlayerHats.Receive(user, packet.Hats[i], packet.ChefHats[i], packet.DefaultHats[i]);
            }
            if (!packet.ServerSnapshot) Broadcast();
        }
    }
}
