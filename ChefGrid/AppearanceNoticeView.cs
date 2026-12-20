using UnityEngine;
using UnityEngine.UI;

namespace OC2DIYChef
{
    // Display on the Unity thread without taking focus from the grid or game.
    internal static class AppearanceNoticeView
    {
        static GameObject root;
        static Font ownedFont;
        static float until;

        internal static void Tick()
        {
            if (root != null && Time.realtimeSinceStartup < until) return;
            if (root != null) Close();
            var notice = AppearanceNotice.Take();
            if (notice == null) return;
            try
            {
                var key = notice.Cause == AppearanceNotice.Reason.Decoded ? TextKey.ShareDecodedLimit :
                    notice.Cause == AppearanceNotice.Reason.Transfer ? TextKey.ShareTransferLimit : TextKey.ShareProtocolV1Limit;
                int limit = notice.Cause == AppearanceNotice.Reason.Transfer ? AppearancePackage.MaxSize :
                    AppearanceLimitException.DecodedLimit;
                string message = notice.Cause == AppearanceNotice.Reason.ProtocolV1
                    ? I18n.Format(key, notice.Name)
                    : I18n.Format(key, notice.Name, limit / (1024 * 1024));
                Show(message);
                until = Time.realtimeSinceStartup + 7f;
            }
            catch (System.Exception error)
            {
                Close();
                DIYChefPlugin.Warn("Appearance warning UI: " + error.Message);
            }
        }

        static void Show(string message)
        {
            root = new GameObject("DIYChefAppearanceNotice", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Object.DontDestroyOnLoad(root);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 2200;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            panel.rectTransform.SetParent(root.transform, false);
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(0.5f, 1);
            panel.rectTransform.anchoredPosition = new Vector2(0, -100);
            panel.rectTransform.sizeDelta = new Vector2(1100, 144);
            panel.color = new Color(0.06f, 0.12f, 0.18f, 0.96f);
            panel.raycastTarget = false;

            var label = new GameObject("Message", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(panel.transform, false);
            label.rectTransform.sizeDelta = new Vector2(1040, 124);
            label.raycastTarget = label.supportRichText = false;
            ownedFont = Font.CreateDynamicFontFromOSFont(I18n.GetUiOsFontCandidates(I18n.CurrentLanguage), 32);
            label.font = ownedFont != null ? ownedFont : Resources.GetBuiltinResource<Font>("Arial.ttf");
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 16;
            label.resizeTextMaxSize = 32;
            label.color = new Color(1f, 0.9f, 0.65f);
            label.text = message;
        }

        internal static void Close()
        {
            if (root != null) Object.Destroy(root);
            if (ownedFont != null) Object.Destroy(ownedFont);
            root = null;
            ownedFont = null;
        }
    }
}
