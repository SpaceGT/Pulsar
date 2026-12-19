using System.Diagnostics;
using HarmonyLib;
using Pulsar.Legacy.Loader;
using Sandbox;

namespace Pulsar.Legacy.Patch;

[HarmonyPatchCategory("Early")]
[HarmonyPatch(typeof(MySandboxGame), "ExitThreadSafe")]
internal class Patch_ExitThreadSafe
{
    [HarmonyPriority(Priority.Last)]
    public static bool Prefix()
    {
        Launcher.Game.DiscordRpc?.Dispose();
        LoaderTools.SaveTextureCache();
        Process.GetCurrentProcess().Kill();
        return false;
    }
}
