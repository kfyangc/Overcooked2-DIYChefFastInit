using System;
using System.Collections.Generic;

namespace OC2DIYChef
{
    // A press is still a click until the pointer travels eight canvas pixels.
    // Only the draft changes during a drag. The roster stays in file order.
    internal sealed class ChefGridReorder
    {
        internal int Source { get; private set; } = -1;
        internal int Target { get; private set; } = -1;
        internal List<ChefGridEntry> Draft { get; private set; }
        internal bool Pressed { get { return Source >= 0; } }
        internal bool Dragging { get { return Draft != null; } }

        float pressX, pressY, nextScroll;
        int edge, position;

        internal void Press(int index, float x, float y)
        {
            Cancel();
            Source = position = index;
            pressX = x;
            pressY = y;
        }

        internal void Cancel()
        {
            Source = Target = -1;
            edge = 0;
            Draft = null;
        }

        internal void Move(ChefGridPanelLayout layout, List<ChefGridEntry> items, ref int firstRow,
            float x, float y, float now, int wheel, bool held)
        {
            if (!Pressed) return;
            if (!Dragging)
            {
                float dx = x - pressX, dy = y - pressY;
                if (dx * dx + dy * dy < 64f) return;
                Draft = new List<ChefGridEntry>(items);
            }

            bool inside = x >= layout.GridLeft && x < layout.GridLeft + layout.GridWidth &&
                y >= layout.GridTop && y < layout.GridTop + layout.GridHeight;
            int direction = !inside ? 0 : y < layout.GridTop + 32 ? -1 :
                y >= layout.GridTop + layout.GridHeight - 32 ? 1 : 0;
            if (edge != direction || wheel != 0)
            {
                edge = direction;
                nextScroll = now + 0.35f;
            }
            // Never change rows at the instant of release.
            if (inside && held)
            {
                int rows = wheel;
                if (edge != 0 && now >= nextScroll)
                {
                    rows = edge;
                    nextScroll = now + 0.16f;
                }
                firstRow = Math.Max(0, Math.Min(layout.LastFirstRow(items.Count), firstRow + rows));
            }

            Target = -1;
            if (inside)
            {
                // Split gutters at the midpoint and allow dropping in the unused
                // area of the last page to append to the list.
                float pitch = layout.Side + layout.Gap;
                int col = (int)((x - layout.GridLeft + layout.Gap * 0.5f) / pitch);
                int row = (int)((y - layout.GridTop + layout.Gap * 0.5f) / pitch);
                Target = Math.Min(items.Count - 1, (firstRow + row) * layout.Columns + col);
            }
            int next = Target < 0 ? Source : Target;
            if (next == position) return;
            Draft.RemoveAt(position);
            Draft.Insert(next, items[Source]);
            position = next;
        }
    }
}
