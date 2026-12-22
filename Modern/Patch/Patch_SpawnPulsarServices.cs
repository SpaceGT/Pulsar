using HarmonyLib;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.DCS.Components;
using Pulsar.Modern.Components;

namespace Pulsar.Modern.Patch;

// Spawns the "Pulsar Services" entity on the GameCoreScene right after Game2.PostEngineInit
// has created "Core Game Systems", "Core Game Data", "Persistent Game Data" and
// "Game Client Services", so the Pulsar components can resolve their [Service] fields.
[HarmonyPatchCategory("Early")]
[HarmonyPatch(typeof(Keen.Game2.GameApp), "PostEngineInit")]
internal static class Patch_SpawnPulsarServices
{
    public static void Postfix(Entity engine)
    {
        var coreScene = (GameCoreScene)engine.Scene.UserObject;
        coreScene
            .Dynamic()
            .Create(
                "Pulsar Services",
                typeof(PulsarUIComponent),
                typeof(PulsarGameLifecycleComponent),
                typeof(PulsarShortcutsComponent),
                typeof(PulsarDebugComponent),
                typeof(PulsarWorkshopComponent)
            );
    }
}
