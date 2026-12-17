using System;
using System.Collections.Generic;
namespace HarmonyLib
{
    class HarmonyPostfix : Attribute { }
    class HarmonyPatch : Attribute { public HarmonyPatch(Type type, string method) { } }
}
namespace Steamworks
{
    public struct CSteamID
    {
        public ulong m_SteamID;
        public CSteamID(ulong value) { m_SteamID = value; }
    }
    static class SteamUser { public static CSteamID GetSteamID() { return new CSteamID(10); } }
    static class SteamMatchmaking
    {
        public static readonly Dictionary<ulong, string> Values = new Dictionary<ulong, string>();
        public static ulong[] Members = { 10, 20, 30 };
        public static int GetNumLobbyMembers(CSteamID lobby) { return Members.Length; }
        public static CSteamID GetLobbyMemberByIndex(CSteamID lobby, int i) { return new CSteamID(Members[i]); }
        public static void SetLobbyMemberData(CSteamID lobby, string key, string value) { Values[10] = value; }
        public static string GetLobbyMemberData(CSteamID lobby, CSteamID member, string key)
        {
            string value;
            return Values.TryGetValue(member.m_SteamID, out value) ? value : "";
        }
    }
}
namespace UnityEngine { static class Time { public static float realtimeSinceStartup; } }
namespace Team17.Online
{
    sealed class SteamOnlineMultiplayerSessionTransportCoordinator { }
    static class SteamPlayerManager { internal static bool Initialized = true; }
    public class Platform { public Steamworks.CSteamID m_steamId; }
}
namespace OC2DIYChef
{
    static class DIYChefPlugin { public static void Warn(string message) { throw new Exception(message); } }
    static class ChefGridMenu { public static object Active = null; }
    static class ChefGridLobby { public static bool Blocking = false; }
    static class ChefSelectionMenu { public static bool Editing = false; }
    sealed class AppearanceSource
    {
        public const byte ResourceFormatVersion = 1;
        public string Hash, Error = null;
    }
    sealed class SourceIndex { internal void Prioritize(string hash) { } }
    sealed class ChefCatalog
    {
        public Dictionary<string, DIYChefAvatarData> Installed = new Dictionary<string, DIYChefAvatarData>();
    }
}

namespace OC2DIYChef
{
    static class PackageStore { internal static bool Enabled = false; }
    sealed class RoomPackages
    {
        internal static Func<string, bool, bool> LastCanShare;
        internal RoomPackages(ulong session, int kib, Func<string, bool, bool> canShare = null) { LastCanShare = canShare; }
        internal void Poll(Steamworks.CSteamID lobby, AppearanceSnapshot local, Dictionary<ulong, PeerAppearance> peers, double now) { }
        internal void Pump(double now) { }
        internal static int Ready = ChefIdentity.Missing;
        internal int Chef(ulong owner, string source) { return Ready; }
        internal string Hat(ulong owner, string source) { return PlayerHats.Inherit; }
        internal void Close() { Ready = ChefIdentity.Missing; }
    }
}
