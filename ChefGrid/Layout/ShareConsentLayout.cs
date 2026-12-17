namespace OC2DIYChef
{
    // Pure managed 1920x1080 layout geometry for the first-run appearance sharing consent modal.
    // Shared identically between UI construction and pointer hit-testing.
    internal static class ShareConsentLayout
    {
        internal const float CanvasWidth = 1920f;
        internal const float CanvasHeight = 1080f;

        internal static readonly ChefGridActionRect Board = new ChefGridActionRect(380f, 124f, 1160f, 832f);
        internal static readonly ChefGridActionRect Banner = new ChefGridActionRect(356f, 94f, 680f, 92f);
        internal static readonly ChefGridActionRect TermsCard = new ChefGridActionRect(424f, 214f, 1072f, 198f);
        internal static readonly ChefGridActionRect GuideCard = new ChefGridActionRect(424f, 430f, 1072f, 224f);
        internal static readonly ChefGridActionRect ToggleRow = new ChefGridActionRect(424f, 676f, 1072f, 112f);
        internal static readonly ChefGridActionRect SwitchTrack = new ChefGridActionRect(1356f, 705f, 112f, 54f);
        internal static readonly ChefGridActionRect Confirm = new ChefGridActionRect(670f, 820f, 580f, 78f);

        // 0 = toggle row, 1 = confirm button, -1 = outside interactive controls.
        internal static int HitTest(float x, float y)
        {
            if (ToggleRow.Contains(x, y)) return 0;
            if (Confirm.Contains(x, y)) return 1;
            return -1;
        }
    }
}
