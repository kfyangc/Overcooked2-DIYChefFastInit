using BitStream;
using HarmonyLib;
using OC2DIYChef.Extension;
using Team17.Online.Multiplayer;
using Team17.Online.Multiplayer.Messaging;

namespace OC2DIYChef
{
    public static class OnlinePatch
    {
        public static void Patch(Harmony harmony)
        {
            harmony.PatchAll(typeof(OnlinePatch));
            harmony.Patch(AccessTools.Method("Mailbox:OnMessageReceived"), new HarmonyMethod(typeof(OnlinePatch).GetMethod("MailboxOnMessageReceivedPrefix")), null);
            harmony.Patch(AccessTools.Method("ClientMessenger:OnClientStarted"), null, new HarmonyMethod(typeof(OnlinePatch).GetMethod("ClientMessengerOnClientStartedPostfix")));
        }

        public static bool MailboxOnMessageReceivedPrefix(MessageType type, Serialisable message)
        {
            // Consume both legacy payloads without changing the local catalog or peer hats.
            return type != PlayerHatNetwork.Type && type != DIYChefCustomisation.diyChefMessageType;
        }

        public static void ClientMessengerOnClientStartedPostfix(Client client)
        {
            DIYChefCustomisation.localClient = client;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Message), "Deserialise")]
        public static bool MessageDeserialisePatch(BitStreamReader reader, Message __instance, ref bool __result, ref bool __runOriginal)
        {
            if (!__runOriginal) return false;
            var messageType = (MessageType)reader.ReadByteAhead(8);
            if (messageType == PlayerHatNetwork.Type || messageType == DIYChefCustomisation.diyChefMessageType)
            {
                // Ignore legacy DIYChef/hat wire payloads without parsing them: older plugin
                // versions use different Type 68 layouts, and over-reading BitStreamReader
                // exhausts _bufferLengthInBits (breaking PeerBase.HandleReceivedBatchMessage).
                // Returning false matches vanilla Message.Deserialise so PeerBase skips by length.
                __instance.Type = (MessageType)reader.ReadByte(8);
                __instance.Payload = null;
                __result = false;
                return false;
            }
            return true;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(NetworkMessageTracker), "TrackSentGlobalEvent")]
        public static bool NetworkMessageTrackerTrackSentGlobalEventPatch(MessageType type)
        {
            return type != DIYChefCustomisation.diyChefMessageType && type != PlayerHatNetwork.Type;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(NetworkMessageTracker), "TrackReceivedGlobalEvent")]
        public static bool NetworkMessageTrackerTrackReceivedGlobalEventPatch(MessageType type)
        {
            return type != DIYChefCustomisation.diyChefMessageType && type != PlayerHatNetwork.Type;
        }

    }

}
