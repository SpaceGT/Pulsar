using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Keen.Game2;
using Keen.Game2.Client.UI.InGame;
using Keen.Game2.Client.UI.Library;
using Pulsar.Modern.Launcher;

namespace Pulsar.Modern.Patch;

// Where these live differs between 4.1 and 4.2, but both versions construct them, so grab them then.
[HarmonyPatchCategory("Early")]
[HarmonyPatch]
internal static class Patch_CaptureComponents
{
    private static IEnumerable<MethodBase> TargetMethods() =>
        new[] { typeof(GameAppComponent), typeof(SharedUIComponent), typeof(SessionInGameUISessionComponent) }
            .SelectMany(t => AccessTools.GetDeclaredConstructors(t))
            .Where(c => !c.IsStatic);

    private static void Postfix(object __instance)
    {
        switch (__instance)
        {
            case GameAppComponent app:
                GameCompat.App = app;
                break;
            case SharedUIComponent ui:
                GameCompat.SharedUI = ui;
                break;
            case SessionInGameUISessionComponent inGame:
                GameCompat.InGameUI = inGame;
                break;
        }
    }
}
