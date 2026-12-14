using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BepInEx;
using HarmonyLib;
using Steamworks;
using Team17.Online;
using UnityEngine;
using Transport = Team17.Online.SteamOnlineMultiplayerSessionTransportCoordinator;

namespace ChefSteamProbe
{
    [BepInPlugin(Id, "Chef Steam Probe", "0.1.1")]
    [BepInProcess("Overcooked2.exe")]
    public sealed partial class Probe : BaseUnityPlugin
    {
        const string Id = "oc2.research.chefsteamprobe";
        const string Key = "oc2.chefprobe.v1";
        const int Channel = 24175;
        static Probe instance;
        Harmony hooks;
        Transport current;
        CSteamID lobby;
        ulong self, nonce, owner;
        int revision;
        bool pending;
        string roster, scene;
        readonly Dictionary<ulong, Transfer> peers = new Dictionary<ulong, Transfer>();
        readonly List<Transfer> order = new List<Transfer>();
        readonly List<ulong> members = new List<ulong>();
        readonly byte[] buffer = new byte[Transfer.MaxPacket];
        Upload upload;
        double pollAt, statsAt, lastFrame, earliest, windowStart;
        int frames;
        double peak;
        bool wasBusy;

        void Awake()
        {
            instance = this;
            hooks = new Harmony(Id);
            hooks.PatchAll(typeof(Probe));
            Logger.LogInfo("ready channel=" + Channel + " F7=panel F8=256KiB F9=sweep F10=republish");
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Transport), "Open")]
        static void Opened(Transport __instance, CSteamID lobbyId, bool __result)
        {
            if (__result && instance != null) instance.Begin(__instance, lobbyId);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Transport), "Close")]
        static void Closed(Transport __instance)
        {
            if (instance != null && instance.current == __instance) instance.End();
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Transport), "OnSteamConnectionRequest")]
        static void Requested(Transport __instance, P2PSessionRequest_t param)
        {
            if (instance != null && instance.current == __instance)
                instance.Observe(param.m_steamIDRemote, "session-request");
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Transport), "OnSteamConnectionFail")]
        static void Failed(Transport __instance, P2PSessionConnectFail_t param)
        {
            if (instance != null && instance.current == __instance)
                instance.Observe(param.m_steamIDRemote, "session-failure code=" + param.m_eP2PSessionError);
        }

        void Observe(CSteamID id, string message)
        {
            Transfer link;
            if (peers.TryGetValue(id.m_SteamID, out link))
                Logger.LogInfo(message + " peer=" + Label(link.Remote));
        }

        void Begin(Transport transport, CSteamID room)
        {
            End();
            panelFault = false;
            current = transport;
            lobby = room;
            nonce = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0) | 1UL;
            upload = new Upload();
            pending = true;
            earliest = windowStart = pollAt = lastFrame = Time.realtimeSinceStartup;
            statsAt = earliest + 2;
            Logger.LogInfo("room-open local=" + Label(nonce));
        }

        void End()
        {
            if (current != null) Logger.LogInfo("room-close peers=" + peers.Count + " busy=" + wasBusy);
            current = null;
            peers.Clear();
            revisions.Clear();
            hostMs = 0;
            nextPanel = 0;
            members.Clear();
            order.Clear();
            self = owner = 0;
            roster = scene = null;
            revision = frames = 0;
            peak = 0;
            wasBusy = false;
        }

        void OnDestroy()
        {
            if (panelFont != null) Destroy(panelFont);
            instance = null;
            End();
            if (hooks != null) hooks.UnpatchAll(Id);
        }

        static string Label(ulong n) { return (n & 65535).ToString("X4"); }

        string Role(ulong id)
        {
            return (owner == id ? "owner" : "guest") + "@" + members.IndexOf(id);
        }

        void Discover(double now)
        {
            pollAt = now + 0.5;
            self = SteamUser.GetSteamID().m_SteamID;
            owner = SteamMatchmaking.GetLobbyOwner(lobby).m_SteamID;
            members.Clear();
            revisions.Clear();
            int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < count; ++i)
                members.Add(SteamMatchmaking.GetLobbyMemberByIndex(lobby, i).m_SteamID);
            if (self == 0 || !members.Contains(self))
            {
                if (roster != "waiting") Logger.LogInfo("waiting for local lobby membership");
                roster = "waiting";
                peers.Clear();
                order.Clear();
                pending = true;
                return;
            }

            if (pending)
            {
                string value = nonce.ToString("X16") + "." + (++revision);
                SteamMatchmaking.SetLobbyMemberData(lobby, Key, value);
                Logger.LogInfo("published " + Role(self) + " revision=" + revision);
                pending = false;
            }

            var map = new StringBuilder("roster local=" + Role(self));
            var active = new List<ulong>();
            foreach (ulong id in members)
            {
                var peer = new CSteamID(id);
                string value = SteamMatchmaking.GetLobbyMemberData(lobby, peer, Key);
                ulong token;
                map.Append(" ").Append(Role(id)).Append("=");
                if (String.IsNullOrEmpty(value) || value.Length < 18 || value.Length > 28 || value[16] != '.' ||
                    !UInt64.TryParse(value.Substring(0, 16), NumberStyles.HexNumber,
                        CultureInfo.InvariantCulture, out token) || token == 0)
                {
                    map.Append("-");
                    continue;
                }
                int rev;
                if (!Int32.TryParse(value.Substring(17), out rev) || rev < 1) { map.Append("?"); continue; }
                map.Append(Label(token)).Append(".").Append(rev);
                revisions[id] = rev;
                if (id == self) continue;
                active.Add(id);
                Transfer existing;
                if (peers.TryGetValue(id, out existing) && existing.Remote == token) continue;
                string tag = Label(token);
                peers[id] = new Transfer(nonce, token,
                    (bytes, length) => SteamNetworking.SendP2PPacket(peer, bytes, (uint)length,
                        EP2PSend.k_EP2PSendReliable, Channel),
                    message => Logger.LogInfo("peer=" + tag + " " + message));
                Logger.LogInfo("discovered peer=" + tag + " " + Role(id) + " afterSec=" + F(now - earliest));
            }
            foreach (ulong old in new List<ulong>(peers.Keys))
                if (!active.Contains(old))
                {
                    Logger.LogInfo("left peer=" + Label(peers[old].Remote));
                    peers.Remove(old);
                }
            order.Clear();
            foreach (ulong id in active) order.Add(peers[id]);
            var users = ClientUserSystem.m_Users;
            for (int i = 0; users != null && i < users.Count; ++i)
            {
                var user = users._items[i];
                if (user == null) continue;
                var platform = user.PlatformID;
                int slot = platform == null ? -1 : members.IndexOf(platform.m_steamId.m_SteamID);
                map.Append(" user").Append(i).Append("=@").Append(slot).Append("/")
                   .Append(user.Machine).Append("/").Append(user.Engagement).Append("/").Append(user.Split);
            }
            string next = map.ToString();
            if (roster != next) Logger.LogInfo(next);
            roster = next;
        }

        void Drain(double now)
        {
            uint length;
            for (int i = 0; i < 16 && SteamNetworking.IsP2PPacketAvailable(out length, Channel); ++i)
            {
                CSteamID from;
                if (!SteamNetworking.ReadP2PPacket(buffer, (uint)buffer.Length, out length, out from, Channel)) break;
                Transfer link;
                if (length <= buffer.Length && peers.TryGetValue(from.m_SteamID, out link))
                    link.Receive(buffer, (int)length, now);
            }
        }

        static string F(double value) { return value.ToString("F2", CultureInfo.InvariantCulture); }

        void Measure(double now, bool busy)
        {
            double elapsed = now - lastFrame;
            lastFrame = now;
            frames++;
            peak = Math.Max(peak, elapsed);
            if (now < statsAt && busy == wasBusy) return;
            double span = now - windowStart;
            windowStart = now;
            var msg = new StringBuilder("window busy=").Append(wasBusy)
                .Append(" frames=").Append(frames).Append(" meanMs=").Append(F(span * 1000 / frames))
                .Append(" peakMs=").Append(F(peak * 1000));
            if (owner != self)
            {
                // The lobby can be open before the game client exists.
                msg.Append(" hostOneWayMs=");
                try
                {
                    var controller = GameUtils.RequestManager<MultiplayerController>();
                    hostMs = controller == null ? 0 : controller.GetClientConnectionStats(true).m_fLatency * 1000;
                    msg.Append(hostMs > 0 ? F(hostMs) : "NA");
                }
                catch (NullReferenceException) { hostMs = 0; msg.Append("NA"); }
            }
            foreach (var pair in peers)
            {
                P2PSessionState_t state;
                if (SteamNetworking.GetP2PSessionState(new CSteamID(pair.Key), out state))
                    msg.Append(" peer=").Append(Label(pair.Value.Remote)).Append(" relay=").Append(state.m_bUsingRelay)
                       .Append(" queueBytes=").Append(state.m_nBytesQueuedForSend).Append(" error=").Append(state.m_eP2PSessionError);
            }
            Logger.LogInfo(msg.ToString());
            frames = 0;
            peak = 0;
            statsAt = now + 2;
            wasBusy = busy;
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F7)) { panelVisible = !panelVisible; nextPanel = 0; }
            if (current == null) return;
            try
            {
                if (!SteamPlayerManager.Initialized) { End(); return; }
                double now = Time.realtimeSinceStartup;
                string next = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                if (scene != next) { scene = next; Logger.LogInfo("scene=" + scene); }
                bool quick = Input.GetKeyDown(KeyCode.F8);
                bool sweep = Input.GetKeyDown(KeyCode.F9);
                if (Input.GetKeyDown(KeyCode.F10)) { pending = true; pollAt = now; }
                if (quick || sweep || now >= pollAt || (pending && roster != "waiting")) Discover(now);
                if (quick || sweep)
                {
                    Logger.LogInfo("start targets=" + order.Count);
                    foreach (var link in order) link.Start(sweep, now);
                }
                Drain(now);
                bool busy = false;
                foreach (var link in order)
                {
                    link.Tick(now);
                    busy |= link.Sending || link.Receiving;
                }
                upload.Pump(order, now);
                Measure(now, busy);
            }
            catch (Exception ex)
            {
                panelFault = true;
                Logger.LogWarning("probe paused until next room: " + ex);
                End();
            }
        }
    }
}
