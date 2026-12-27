using System;
using Mono.Cecil;

namespace OC2DIYChef
{
    internal static class LegacyChefIdentity
    {
        // The original 1.0 through 1.3 DLLs all report AssemblyVersion 1.0.0.0.
        // Read the BepInPlugin declaration without loading any code from the old DLL.
        internal static bool IsLegacyPlugin(string path)
        {
            try
            {
                using (var module = ModuleDefinition.ReadModule(path))
                {
                    bool found = false;
                    foreach (var type in module.GetTypes())
                    foreach (var attribute in type.CustomAttributes)
                    {
                        if (attribute.AttributeType.FullName != "BepInEx.BepInPlugin") continue;
                        var args = attribute.ConstructorArguments;
                        if (args.Count != 3 ||
                            !string.Equals(args[0].Value as string, ConfigSettings.PluginGuid, StringComparison.OrdinalIgnoreCase) ||
                            new Version((string)args[2].Value).Major >= 2) return false;
                        found = true;
                    }
                    return found;
                }
            }
            catch (Exception) { return false; }
        }
    }
}
