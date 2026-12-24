using System;
using HarmonyLib;
using System.Reflection;

namespace OC2DIYChef.Extension
{
    public static class ClientEmoteWheelExtension
    {
        static readonly FieldInfo fieldInfo_m_downButton = AccessTools.Field(typeof(ClientEmoteWheel), "m_downButton");
        static readonly FieldInfo fieldInfo_m_upButton = AccessTools.Field(typeof(ClientEmoteWheel), "m_upButton");
        static readonly FieldInfo fieldInfo_m_emoteWheel = AccessTools.Field(typeof(ClientEmoteWheel), "m_emoteWheel");
        static readonly FieldInfo fieldInfo_m_emoteSelector = AccessTools.Field(typeof(ClientEmoteWheel), "m_emoteSelector");
        static readonly FieldInfo fieldInfo_m_xMovement = AccessTools.Field(typeof(ClientEmoteWheel), "m_xMovement");
        static readonly FieldInfo fieldInfo_m_yMovement = AccessTools.Field(typeof(ClientEmoteWheel), "m_yMovement");
        static readonly FieldInfo fieldInfo_m_player = AccessTools.Field(typeof(EmoteWheel), "m_player");

        internal static int LobbyChefStep(this ClientEmoteWheel instance)
        {
            // RefreshInputVars can clear the bindings before the Update postfix runs.
            var up = (ILogicalButton)fieldInfo_m_upButton.GetValue(instance);
            if (up == null) return 0;
            var down = (ILogicalButton)fieldInfo_m_downButton.GetValue(instance);
            if (down == null) return 0;
            int step = up.JustPressed() ? 1 : (down.JustPressed() ? -1 : 0);
            if (step == 0) return 0;

            var x = (ILogicalValue)fieldInfo_m_xMovement.GetValue(instance);
            var y = (ILogicalValue)fieldInfo_m_yMovement.GetValue(instance);
            if (x == null || y == null) return 0;
            return Math.Abs(x.GetValue()) <= 0.01 && Math.Abs(y.GetValue()) >= 0.99 ? step : 0;
        }

        public static EmoteWheel get_m_emoteWheel(this ClientEmoteWheel instance)
        {
            return (EmoteWheel)fieldInfo_m_emoteWheel.GetValue(instance);
        }

        public static EmoteSelector get_m_emoteSelector(this ClientEmoteWheel instance)
        {
            return (EmoteSelector)fieldInfo_m_emoteSelector.GetValue(instance);
        }

        public static PlayerInputLookup.Player get_m_player(this EmoteWheel instance)
        {
            return (PlayerInputLookup.Player)fieldInfo_m_player.GetValue(instance);
        }
    }
}
