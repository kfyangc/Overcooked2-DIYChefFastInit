using System;
using System.Collections.Generic;

namespace OC2DIYChef
{
    public enum RandomChefMode
    {
        Off = 0,
        OnStartup = 1,
        PerLevel = 2
    }

    // Pure managed random-selection algorithm shared by startup random,
    // per-level random, and the chef grid's one-click random roll button.
    internal static class RandomChefPicker
    {
        // Picks an index in [0, poolCount). Prefers indices not equal to currentIndex
        // and not in takenIndices; falls back to != currentIndex, then any valid index.
        internal static int PickIndex(int poolCount, int currentIndex, ICollection<int> takenIndices, Func<int, int> nextInt)
        {
            if (poolCount <= 0) return -1;
            if (poolCount == 1) return 0;

            var preferred = new List<int>(poolCount);
            var fallback = new List<int>(poolCount);
            for (int i = 0; i < poolCount; i++)
            {
                if (i == currentIndex) continue;
                fallback.Add(i);
                if (takenIndices == null || !takenIndices.Contains(i))
                    preferred.Add(i);
            }

            if (preferred.Count > 0)
                return preferred[ClampRandom(nextInt, preferred.Count)];
            if (fallback.Count > 0)
                return fallback[ClampRandom(nextInt, fallback.Count)];
            return ClampRandom(nextInt, poolCount);
        }

        static int ClampRandom(Func<int, int> nextInt, int count)
        {
            if (count <= 1) return 0;
            int value = nextInt != null ? nextInt(count) : 0;
            if (value < 0) value = -value;
            return value % count;
        }
    }
}
