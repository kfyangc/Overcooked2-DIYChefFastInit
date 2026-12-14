using System;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;
using static ChefSteamProbe.I18n;

namespace ChefSteamProbe
{
    public sealed partial class Probe
    {
        readonly Dictionary<ulong, int> revisions = new Dictionary<ulong, int>();
        readonly List<Line> lines = new List<Line>();
        bool panelVisible = true, panelFault;
        double nextPanel;
        float hostMs;
        Font panelFont;
        GUIStyle style;
        const int Width = 490;
        const int Height = 24;
        static readonly Color Mint = new Color(0.38f, 0.96f, 0.77f);
        static readonly Color Sky = new Color(0.54f, 0.81f, 1f);
        static readonly Color Orange = new Color(1f, 0.69f, 0.35f);
        static readonly Color Dim = new Color(0.73f, 0.79f, 0.86f);

        struct Line
        {
            internal string Text;
            internal Color Tint;
            internal float Fraction;
        }

        void Add(string text, Color tint, float fraction = 0)
        {
            lines.Add(new Line { Text = text, Tint = tint, Fraction = fraction });
        }

        void Flow(TextKey direction, Progress p)
        {
            if (p.State == Phase.Idle) return;
            string text = Get(direction) + "   " + Get(p.State);
            if (p.Steps > 1) text += "   [" + p.Step + "/" + p.Steps + "]";
            if (p.Total > 0)
            {
                text += "   " + p.Bytes / 1024 + "/" + p.Total / 1024 + " KiB";
                if (p.Seconds > 0)
                    text += "   " + F(p.Seconds) + " s   " + Math.Round(p.Total / (1024 * p.Seconds)) + " KiB/s";
            }
            bool failed = p.State == Phase.Timeout || p.State == Phase.Corrupt || p.State == Phase.Failed;
            Add(text, failed ? Orange : p.State == Phase.Verified ? Mint : Color.white,
                p.State == Phase.Moving ? (float)p.Bytes / p.Total : 0);
        }

        void Snapshot()
        {
            lines.Clear();
            if (Refresh() || style == null)
            {
                if (panelFont != null) Destroy(panelFont);
                panelFont = Font.CreateDynamicFontFromOSFont(new[] {
                    "Microsoft YaHei", "Microsoft JhengHei", "Yu Gothic", "Malgun Gothic", "Segoe UI", "Arial"
                }, 16);
                style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft,
                    clipping = TextClipping.Clip, wordWrap = false, richText = false, padding = new RectOffset() };
                if (panelFont != null) style.font = panelFont;
            }
            string title = "Steam P2P     F7 " + Get(TextKey.Hide);
            if (current == null || pending || self == 0)
            {
                Add(title + "      " + Get(panelFault ? TextKey.Paused : TextKey.WaitingRoom),
                    panelFault ? Orange : Dim);
                return;
            }
            title += "      " + Get(owner == self ? TextKey.Host : TextKey.Guest) + " " + Label(nonce) + "." + revision;
            if (owner != self && hostMs > 0)
                title += "      " + Get(TextKey.HostDelay) + " " + Math.Round(hostMs) + " ms";
            Add(title, Color.white);
            if (peers.Count == 0) Add(Get(TextKey.NoPeer), Orange);
            foreach (ulong id in members)
            {
                Transfer link;
                if (!peers.TryGetValue(id, out link)) continue;
                string name = Get(id == owner ? TextKey.Host : TextKey.Guest) + " " + Label(link.Remote) + "." + revisions[id];
                P2PSessionState_t state;
                bool known = SteamNetworking.GetP2PSessionState(new CSteamID(id), out state);
                bool active = known && state.m_bConnectionActive != 0;
                TextKey route = !active ? TextKey.Unknown : state.m_bUsingRelay != 0 ? TextKey.Relay : TextKey.Direct;
                string info = name + "      " + Get(route);
                if (known) info += "      " + Get(TextKey.Queue) + " " + state.m_nBytesQueuedForSend + " B";
                bool error = known && state.m_eP2PSessionError != 0;
                if (error) info += "      " + Get(TextKey.Error) + " " + state.m_eP2PSessionError;
                Add(info, error ? Orange : active ? Sky : Dim);
                Flow(TextKey.Send, link.Outgoing);
                Flow(TextKey.Receive, link.Incoming);
            }
            Add("F8  256 KiB       F9  " + Get(TextKey.Sweep) + "       F10  " + Get(TextKey.Publish), Dim);
        }

        // Read-only IMGUI. No controls, layout participation or input capture.
        void OnGUI()
        {
            if (!panelVisible || Event.current.type != EventType.Repaint) return;
            int depth = GUI.depth;
            Color old = GUI.color;
            try
            {
                double now = Time.realtimeSinceStartup;
                if (now >= nextPanel || style == null)
                {
                    nextPanel = now + 0.2;
                    Snapshot();
                }
                float scale = Mathf.Min(Screen.height / 900f, (Screen.width - 24f) / Width);
                scale = Mathf.Min(1.5f, Mathf.Max(0.5f, scale));
                float x = Screen.width - Width * scale - 12, y = 12;
                GUI.depth = -10000;
                GUI.color = new Color(0.025f, 0.055f, 0.09f, 0.91f);
                GUI.DrawTexture(new Rect(x, y, Width * scale, (lines.Count * Height + 16) * scale), Texture2D.whiteTexture);
                y += 8 * scale;
                foreach (Line line in lines)
                {
                    var rect = new Rect(x + 12 * scale, y, (Width - 24) * scale, Height * scale);
                    if (line.Fraction > 0)
                    {
                        GUI.color = new Color(0.15f, 0.51f, 0.62f, 0.42f);
                        GUI.DrawTexture(new Rect(rect.x, y, rect.width * line.Fraction, rect.height), Texture2D.whiteTexture);
                    }
                    GUI.color = Color.white;
                    style.normal.textColor = line.Tint;
                    style.fontSize = Mathf.RoundToInt(16 * scale);
                    GUI.Label(rect, line.Text, style);
                    y += rect.height;
                }
            }
            catch (Exception ex)
            {
                panelVisible = false;
                Logger.LogWarning("panel hidden: " + ex);
            }
            finally { GUI.color = old; GUI.depth = depth; }
        }
    }
}
