namespace OC2DIYChef
{
    internal struct ChefGridControlEvents
    {
        internal bool Accept, Cancel, CycleHat;
        internal int Direction;
    }

    // Own binding changes, first observation, press edges and directional repeat.
    // Callers supply raw mapped state even while disabled; opening/held input is
    // consumed here rather than requiring a second observation flag in each menu.
    internal sealed class ChefGridControls
    {
        bool acceptWasDown, cancelWasDown, cancelArmed, hatWasDown, needsNeutral;
        int previousDirection = -1;
        float repeatAt;
        bool hasBinding, observed;
        int boundPad, boundSide;

        // Native usersChanged refreshes recreate PlayerGameInput after chef selection.
        // Preserve held-button edges and repeat deadlines for the same device and side.
        internal void Bind(int pad, int side)
        {
            if (hasBinding && boundPad == pad && boundSide == side) return;
            hasBinding = true;
            observed = false;
            boundPad = pad;
            boundSide = side;
            acceptWasDown = cancelWasDown = cancelArmed = hatWasDown = needsNeutral = false;
            previousDirection = -1;
            repeatAt = 0;
        }

        internal ChefGridControlEvents Poll(int direction, bool accept, bool cancel, float now, bool active, bool cycleHat = false)
        {
            active &= observed;
            observed = true;
            bool cancelReleased = active && cancelArmed && !cancel;
            if (!active) cancelArmed = false;
            else if (cancel && !cancelWasDown) cancelArmed = true;
            else if (!cancel) cancelArmed = false;
            var result = new ChefGridControlEvents {
                Accept = active && accept && !acceptWasDown,
                Cancel = cancelReleased,
                CycleHat = active && cycleHat && !hatWasDown,
                Direction = -1 };
            acceptWasDown = accept;
            cancelWasDown = cancel;
            hatWasDown = cycleHat;
            if (!active)
            {
                needsNeutral = direction >= 0;
                previousDirection = -1;
                return result;
            }
            if (needsNeutral)
            {
                if (direction >= 0) return result;
                needsNeutral = false;
            }
            if (direction >= 0 && (direction != previousDirection || now >= repeatAt))
            {
                repeatAt = now + (direction != previousDirection ? 0.35f : 0.1f);
                result.Direction = direction;
            }
            previousDirection = direction;
            return result;
        }
    }
}
