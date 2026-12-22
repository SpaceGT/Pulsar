using HarmonyLib;
using Keen.Game2.Client.UI.InGame;
using Pulsar.Modern.Components;

namespace Pulsar.Modern.Patch;

[HarmonyPatchCategory("Late")]
[HarmonyPatch(typeof(SessionInGameUISessionComponent), "OpenQuickLoadDialog")]
internal class Patch_QuickLoadDialog
{
    // This is meant to prevent the reload world dialog from
    // conflicting with Pulsar's reload game dialog.
    public static bool Prefix(SessionInGameUISessionComponent __instance)
    {
        PulsarShortcutsComponent shortcuts = null;
        __instance._sharedUI.Scene.ForEach<PulsarShortcutsComponent>(c => shortcuts ??= c);
        if (shortcuts?.ReloadKeyPressed == true)
        {
            shortcuts.ReloadKeyPressed = false;
            return false;
        }

        return true;
    }
}
