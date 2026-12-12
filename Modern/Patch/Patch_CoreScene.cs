using HarmonyLib;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;

namespace Pulsar.Modern.Patch;

// Since 4.2 GameAppComponent and the shared UI live in the game's core scene, not on the engine.
[HarmonyPatchCategory("Early")]
[HarmonyPatch(typeof(Keen.Game2.Game2), "CreateEngine")]
internal static class Patch_CoreScene
{
    public static GameCoreScene Scene { get; private set; }

    public static void Postfix(Keen.Game2.Game2 __instance)
    {
        Scene = Traverse.Create(__instance).Property<GameCoreScene>("CoreScene").Value;
    }
}
