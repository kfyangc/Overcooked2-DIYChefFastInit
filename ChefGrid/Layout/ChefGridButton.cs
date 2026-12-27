using UnityEngine;
using UnityEngine.UI;

namespace OC2DIYChef
{
    public sealed partial class ChefGridMenu
    {
        // Shared by the selection toolbar and the preference editor. Hit testing
        // uses the very same rectangle that positioned the face and its depth.
        sealed class GridButton
        {
            internal ChefGridActionRect Bounds;
            internal ChefGridGraphic Face, Depth, Icon;
            internal Text Label;
            internal Shadow Shadow;

            internal void Show(bool visible)
            {
                if (Face.gameObject.activeSelf == visible) return;
                Depth.gameObject.SetActive(visible);
                Face.gameObject.SetActive(visible);
            }

            internal void Paint(string label, bool hovered, bool enabled = true, bool active = false)
            {
                if (!enabled)
                {
                    Face.Fill(ChefGridTheme.MutedTop, ChefGridTheme.MutedBottom);
                    Depth.Fill(ChefGridTheme.MutedDepth);
                }
                else if (hovered)
                {
                    Face.Fill(ChefGridTheme.HoverTop, ChefGridTheme.HoverBottom);
                    Depth.Fill(ChefGridTheme.HoverDepth);
                }
                else if (active)
                {
                    Face.Fill(ChefGridTheme.ReadyTop, ChefGridTheme.ReadyBottom);
                    Depth.Fill(ChefGridTheme.ReadyDepth);
                }
                else
                {
                    Face.Fill(ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
                    Depth.Fill(ChefGridTheme.ButtonDepth);
                }
                Color ink = enabled ? Color.white : ChefGridTheme.SubInk;
                if (Icon != null) Icon.Fill(ink);
                if (Label != null)
                {
                    Label.text = label;
                    Label.color = ink;
                    Shadow.enabled = enabled;
                }
            }
        }

        GridButton BuildButton(Transform parent, string id, ChefGridActionRect r,
            ChefGridGraphic.ShapeKind icon = ChefGridGraphic.ShapeKind.Box, int size = 22,
            float radius = 27f, bool iconOnly = false)
        {
            var button = new GridButton { Bounds = r };
            button.Depth = Box(parent, id + "Depth", r.X, r.Y + 5f, r.Width, r.Height, radius, ChefGridTheme.ButtonDepth);
            button.Face = Box(parent, id + "Face", r.X, r.Y, r.Width, r.Height, radius, ChefGridTheme.ButtonTop, ChefGridTheme.ButtonBottom);
            float inset = 12f;
            if (icon != ChefGridGraphic.ShapeKind.Box)
            {
                float side = Mathf.Min(26f, r.Height * 0.5f);
                float x = iconOnly ? (r.Width - side) * 0.5f : 16f;
                button.Icon = Box(button.Face.transform, id + "Icon", x, (r.Height - side) * 0.5f,
                    side, side, 0f, Color.white, Color.white, icon);
                inset = x + side + 6f;
            }
            if (!iconOnly)
            {
                button.Label = FittedLabel(button.Face.transform, id + "Text", inset, 0, r.Width - inset - 12f, r.Height, size, Color.white);
                button.Shadow = AddShadow(button.Label);
            }
            return button;
        }

        Text FittedLabel(Transform parent, string id, float x, float y, float width, float height, int size,
            Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var text = Label(parent, id, "", x, y, width, height, size, color, true, anchor);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = size;
            return text;
        }
    }
}
