namespace OC2DIYChef
{
    // Only non-negative IDs index the append-only, process-local catalog.
    internal static class ChefIdentity
    {
        internal const int Official = -1;
        internal const int Missing = -2;

        internal static byte? LegacyID(string[] info)
        {
            foreach (var line in info)
            {
                byte value;
                if (line.StartsWith("ID=") && byte.TryParse(line.Substring(3), out value) && value != 255)
                    return value;
            }
            return null;
        }
    }
}
