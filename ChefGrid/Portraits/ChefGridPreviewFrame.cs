using UnityEngine;

namespace OC2DIYChef
{
    // A manual camera leaves its last full-body render in the same GPU target
    // while the next model is loading. Keep that target bound in both menus.
    internal sealed class ChefGridPreviewFrame
    {
        Texture lastFrame;
        float pendingSince = -1f;
        internal bool ShowSpinner { get; private set; }

        internal Texture Resolve(Texture live, Texture portrait, bool failed, float now)
        {
            if (live != null || failed)
            {
                lastFrame = live;
                pendingSince = -1f;
                ShowSpinner = false;
                return failed ? portrait : live;
            }

            if (pendingSince < 0f) pendingSince = now;
            ShowSpinner = lastFrame != null && now - pendingSince >= 0.25f;
            return lastFrame;
        }
    }
}
