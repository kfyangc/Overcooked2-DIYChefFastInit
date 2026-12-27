namespace OC2DIYChef
{
    internal sealed class ChefGridEditPreview
    {
        ChefGridEntry candidate, current;
        float hoverStart;

        internal ChefGridEntry Target(ChefGridEntry selected, ChefGridEntry hovered, bool pin, float now)
        {
            if (pin || current == null || selected == null) current = selected;
            if (pin || candidate != hovered)
            {
                candidate = hovered;
                hoverStart = now;
            }
            // Debounce leaving a cell too. The gap between two cells should
            // never send a third model request for the pinned selection.
            if (!pin && now - hoverStart >= 0.12f) current = hovered ?? selected;
            return current;
        }
    }
}
