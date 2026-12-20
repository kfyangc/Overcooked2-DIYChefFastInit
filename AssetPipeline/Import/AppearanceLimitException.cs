using System;

namespace OC2DIYChef
{
    internal sealed class AppearanceLimitException : FormatException
    {
        internal const int DecodedLimit = 128 * 1024 * 1024;
        internal readonly bool Transfer;
        internal readonly int Bytes;

        AppearanceLimitException(bool transfer, int bytes)
            : base((transfer ? "Appearance package" : "Decoded appearance") + " exceeds limit at " + bytes + " bytes")
        {
            Transfer = transfer;
            Bytes = bytes;
        }

        internal static void CheckTransfer(long size)
        {
            if (size > AppearancePackage.MaxSize) throw new AppearanceLimitException(true, (int)size);
        }

        // Charge before allocating, including for validation-only and DXT cache hits.
        internal static void Charge(ref int remaining, int bytes)
        {
            if (bytes > remaining) throw new AppearanceLimitException(false, DecodedLimit - remaining + bytes);
            remaining -= bytes;
        }
    }
}
