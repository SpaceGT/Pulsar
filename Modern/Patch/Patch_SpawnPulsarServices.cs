using HarmonyLib;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.DCS.Components;
using Pulsar.Modern.Components;

namespace Pulsar.Modern.Patch;

// Spawns the "Pulsar Services" entity on the GameCoreScene right after GameApp.PostEngineInit
// has created "Core Game Systems", "Core Game Data", "Persistent Game Data" and
// "Game Client Services", so the Pulsar components can resolve their [Service] fields.
[HarmonyPatchCategory("Early")]
[HarmonyPatch(typeof(Keen.Game2.GameApp), "PostEngineInit")]
internal static class Patch_SpawnPulsarServices
{
    // The GameCoreScene hosting the "Pulsar Services" entity. Harmony patches on
    // non-DCS types that cannot receive [Service] injection resolve Pulsar/game
    // services from it via Single<T>().
    internal static GameCoreScene CoreScene { get; private set; }

    public static void Postfix(Entity engine)
    {
        var coreScene = (GameCoreScene)engine.Scene.UserObject;
        CoreScene = coreScene;
        coreScene
            .Dynamic()
            .Create(
                "Pulsar Services",
                typeof(PulsarUIComponent),
                typeof(PulsarGameLifecycleComponent),
                typeof(PulsarShortcutsComponent),
                typeof(PulsarDebugComponent),
                typeof(PulsarWorkshopComponent),
                typeof(PlayerConsentComponent)
            );
    }
}
