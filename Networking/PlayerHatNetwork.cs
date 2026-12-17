using Team17.Online;
using Team17.Online.Multiplayer.Messaging;

namespace OC2DIYChef
{
    // The type is retained for framing legacy packets. All new reports go through
    // the same preview gate and revision as the rest of the local appearance.
    internal static class PlayerHatNetwork
    {
        internal const MessageType Type = (MessageType)68;

        internal static void Send(User user)
        {
            if (user != null && user.IsLocal) SteamAppearance.RequestUpdate();
        }

        internal static void Refresh() { SteamAppearance.RequestUpdate(); }
    }
}
