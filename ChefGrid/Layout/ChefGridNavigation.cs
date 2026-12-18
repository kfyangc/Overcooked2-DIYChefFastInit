using System;

namespace OC2DIYChef
{
    // Independent of Unity so edge rows and growing rosters can be verified offline.
    internal static class ChefGridNavigation
    {
        internal static int Move(int index, int count, int columns, int dx, int dy)
        {
            if (count <= 0) return -1;
            columns = Math.Max(1, columns);
            index = Math.Max(0, Math.Min(index, count - 1));
            if (dx != 0) return Math.Max(0, Math.Min(count - 1, index + Math.Sign(dx)));
            int rows = (count + columns - 1) / columns;
            int row = Math.Max(0, Math.Min(rows - 1, index / columns + Math.Sign(dy)));
            return Math.Min(row * columns + index % columns, count - 1);
        }

        internal static int MoveSelectable(int index, int count, int columns, int dx, int dy, Predicate<int> selectable)
        {
            if (index < 0)
            {
                for (int i = 0; i < count; i++) if (selectable(i)) return i;
                return -1;
            }
            int candidate = index;
            while (true)
            {
                int next = Move(candidate, count, columns, dx, dy);
                if (next < 0 || next == candidate) return index;
                if (selectable(next)) return next;
                candidate = next;
            }
        }

        internal static long PlayerKey(int engagement, int split)
        {
            return ((long)(uint)engagement << 32) | (uint)split;
        }
    }
}
