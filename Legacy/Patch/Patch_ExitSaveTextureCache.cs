using HarmonyLib;
using Pulsar.Legacy.Loader;
using Sandbox;

namespace Pulsar.Legacy.Patch;

// Runs before every prefix that kills the process on exit: Patch_ExitThreadSafe,
// and LinuxCompat's own one on Linux, which may run before Pulsar's.
[HarmonyPatchCategory("Early")]
[HarmonyPatch(typeof(MySandboxGame), "ExitThreadSafe")]
public class Patch_ExitSaveTextureCache
{
    [HarmonyPriority(Priority.First)]
    public static bool Prefix()
    {
        LoaderTools.SaveTextureCache();
        return true;
    }
}
