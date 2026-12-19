using HarmonyLib;
using Keen.Game2.Simulation.RuntimeSystems.Saves;
using Pulsar.Shared;
using Pulsar.Shared.Arguments;

namespace Pulsar.Modern.Patch;

[HarmonyPatchCategory("Early")]
[HarmonyPatch(typeof(GameSaveInfoSessionComponent), "UsedDebugMenu", MethodType.Getter)]
internal class Patch_DisableDebugTamperFlag
{
    public static bool Prepare() => Flags.Current.DebugMenu;

    public static bool Prefix(ref bool __result)
    {
        __result = false;
        return false;
    }
}
