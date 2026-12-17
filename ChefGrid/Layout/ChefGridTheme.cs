using UnityEngine;
using UnityEngine.UI;

namespace OC2DIYChef
{
    internal struct ChefGridPlayerSwatch
    {
        internal Color Top;
        internal Color Bottom;
        internal Color Depth;
        internal Color Text;
        internal Color Badge;
    }

    // LevelBrowser-aligned palette, player-colour derivation, and safe font resolution.
    internal static class ChefGridTheme
    {
        internal static Color Rgb(int hex, byte alpha = 255)
        {
            return new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, alpha);
        }

        // Semi-transparent dark scrim backdrop & 3-layer floating main board
        internal static readonly Color BackdropTop = Rgb(0x061018, 125);
        internal static readonly Color BackdropBottom = Rgb(0x03080e, 158);
        internal static readonly Color BoardDepth = Rgb(0x092e45, 215);
        internal static readonly Color BoardRim = Rgb(0xf3fdff);
        internal static readonly Color BoardTop = Rgb(0xcceefb);
        internal static readonly Color BoardBottom = Rgb(0x7cc4e6);

        // Tilted header banner & chef-hat emblem
        internal static readonly Color BannerTop = Rgb(0x48d0e1);
        internal static readonly Color BannerBottom = Rgb(0x2099be);
        internal static readonly Color BannerDepth = Rgb(0x216e98);
        internal static readonly Color HatSeam = Rgb(0x35acca);

        // Elevated cards, portrait cells & preview stage (soft sky-blue, never stark white)
        internal static readonly Color CardTop = Rgb(0xebf9ff);
        internal static readonly Color CardBottom = Rgb(0xd2eefb);
        internal static readonly Color CardDepth = Rgb(0x629fbe);
        internal static readonly Color DetailDepth = Rgb(0x639fbe);
        internal static readonly Color Divider = Rgb(0xb5dff1);

        internal static readonly Color CellTop = Rgb(0xc8eaf8);
        internal static readonly Color CellBottom = Rgb(0x9ed3eb);
        internal static readonly Color CellSelectedTop = Rgb(0xe0f5ff);
        internal static readonly Color CellSelectedBottom = Rgb(0xb9e3f7);

        internal static readonly Color PreviewStageTop = Rgb(0xc5eaf9);
        internal static readonly Color PreviewStageBottom = Rgb(0x92cee9);
        internal static readonly Color PreviewStageDepth = Rgb(0x71b0cf);

        internal static readonly Color Ink = Rgb(0x144565);
        internal static readonly Color SubInk = Rgb(0x427892);
        internal static readonly Color Deep = Rgb(0x216e98);

        // Controls: idle, active/blue, hover/amber, ready/emerald
        internal static readonly Color IdlePillTop = Rgb(0xb9e4f4);
        internal static readonly Color IdlePillBottom = Rgb(0xa5d8ed);
        internal static readonly Color IdlePillDepth = Rgb(0x84bdd6);

        internal static readonly Color ButtonTop = Rgb(0x3284ad);
        internal static readonly Color ButtonBottom = Rgb(0x216e98);
        internal static readonly Color ButtonDepth = Rgb(0x17557d);

        internal static readonly Color HoverTop = Rgb(0xffb745);
        internal static readonly Color HoverBottom = Rgb(0xff8628);
        internal static readonly Color HoverDepth = Rgb(0xcc661d);

        internal static readonly Color ReadyTop = Rgb(0x39b87c);
        internal static readonly Color ReadyBottom = Rgb(0x238f5d);
        internal static readonly Color ReadyDepth = Rgb(0x176340);

        // Warning/opt-in red accent for affirmative share confirmation
        internal static readonly Color DangerTop = Rgb(0xeb5b5b);
        internal static readonly Color DangerBottom = Rgb(0xcf3838);
        internal static readonly Color DangerDepth = Rgb(0x8f2020);

        // Private / non-shared appearance accent (violet-indigo + lock icon)
        internal static readonly Color PrivateTop = Rgb(0x7c5fd6);
        internal static readonly Color PrivateBottom = Rgb(0x5b40b5);
        internal static readonly Color PrivateDepth = Rgb(0x3e2882);

        internal static readonly Color TagCustomDepth = Rgb(0xd9a157);

        internal static readonly Color MutedTop = Rgb(0xc7dce6);
        internal static readonly Color MutedBottom = Rgb(0xb2cdd9);
        internal static readonly Color MutedDepth = Rgb(0x8aa8b8);

        // Locked overlay & tags
        internal static readonly Color LockedTop = new Color(0.03f, 0.24f, 0.35f, 0.50f);
        internal static readonly Color LockedBottom = new Color(0.02f, 0.16f, 0.25f, 0.84f);
        internal static readonly Color TagOfficialTop = Rgb(0xd4eef9);
        internal static readonly Color TagOfficialBottom = Rgb(0xbce2f3);
        internal static readonly Color TagCustomTop = Rgb(0xffe9c7);
        internal static readonly Color TagCustomBottom = Rgb(0xffd494);
        internal static readonly Color TagCustomInk = Rgb(0x8c4308);
        internal static readonly Color KeyCapTop = Color.white;
        internal static readonly Color KeyCapBottom = Rgb(0xe4f5fc);

        // Scrollbar
        internal static readonly Color ScrollTrack = Rgb(0x98cfe5);
        internal static readonly Color ScrollThumb = Rgb(0x216e98);
        internal static readonly Color ScrollThumbHover = Rgb(0xff9b33);

        // Legacy colour fallback kept for callers/tests if needed.
        internal static readonly Color Cell = CardBottom;
        internal static readonly Color Control = ButtonTop;

        static Font cachedNativeFont;
        static bool nativeFontProbed;

        internal static ChefGridPlayerSwatch DerivePlayerSwatch(Color baseColour)
        {
            Color clamped = new Color(
                Mathf.Clamp01(baseColour.r),
                Mathf.Clamp01(baseColour.g),
                Mathf.Clamp01(baseColour.b),
                1f);
            Color top = Color.Lerp(clamped, Color.white, 0.20f);
            Color bottom = new Color(clamped.r * 0.90f, clamped.g * 0.90f, clamped.b * 0.90f, 1f);
            Color depth = new Color(clamped.r * 0.56f, clamped.g * 0.56f, clamped.b * 0.56f, 1f);
            float luminance = clamped.r * 0.299f + clamped.g * 0.587f + clamped.b * 0.114f;
            Color text = luminance > 0.62f ? Ink : Color.white;
            Color badge = luminance > 0.62f ? new Color(0.08f, 0.27f, 0.40f, 0.18f) : new Color(0f, 0f, 0f, 0.22f);
            return new ChefGridPlayerSwatch
            {
                Top = top,
                Bottom = bottom,
                Depth = depth,
                Text = text,
                Badge = badge
            };
        }

        internal static bool PrefersNativeDisplayFont(SupportedLanguages language)
        {
            switch (language)
            {
                case SupportedLanguages.Chinese:
                case SupportedLanguages.ChineseTraditional:
                case SupportedLanguages.Japanese:
                case SupportedLanguages.Korean:
                case SupportedLanguages.Russian:
                    return false;
                default:
                    return true;
            }
        }

        internal static Font ResolveDisplayFont(Font fallback)
        {
            if (!PrefersNativeDisplayFont(I18n.CurrentLanguage)) return fallback;
            if (cachedNativeFont != null) return cachedNativeFont;
            if (!nativeFontProbed)
            {
                nativeFontProbed = true;
                try
                {
                    var texts = Resources.FindObjectsOfTypeAll<T17Text>();
                    Font candidate = null;
                    for (int i = 0; i < texts.Length; i++)
                    {
                        var text = texts[i];
                        if (text == null || text.font == null) continue;
                        if (text.gameObject.activeInHierarchy)
                        {
                            candidate = text.font;
                            break;
                        }
                        if (candidate == null) candidate = text.font;
                    }
                    cachedNativeFont = candidate;
                }
                catch
                {
                    cachedNativeFont = null;
                }
            }
            return cachedNativeFont != null ? cachedNativeFont : fallback;
        }

        internal static void Shutdown()
        {
            cachedNativeFont = null;
            nativeFontProbed = false;
        }
    }
}
