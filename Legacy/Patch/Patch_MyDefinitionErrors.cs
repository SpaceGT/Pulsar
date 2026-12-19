using HarmonyLib;
using Pulsar.Shared;
using VRage.FileSystem;
using VRage.Game;

namespace Pulsar.Legacy.Patch;

[HarmonyPatchCategory("Early")]
[HarmonyPatch(typeof(MyDefinitionErrors), "Add")]
internal static class Patch_MyDefinitionErrors
{
    public static bool Prefix(MyModContext context, string message)
    {
        if (Patch_Compile.Diagnostics is null || !message.Contains("Compilation"))
            return true;

        string[] trim = [$"Compilation of {MyFileSystem.ModsPath}\\{context.ModId}_", " failed:"];
        string name = Tools.RemoveAll(message, trim);

        LogFile.Error($"Failed to build {name}:");
        foreach (string diagnostic in Patch_Compile.Diagnostics)
            LogFile.Error(diagnostic);

        return false;
    }
}
