using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Pulsar.Legacy.Extensions;
using Sandbox.Game.World;
using VRage.Game.Components.Session;
using VRage.Game.ModAPI;
using ModItem = VRage.Game.MyObjectBuilder_Checkpoint.ModItem;

namespace Pulsar.Legacy.Patch;

[HarmonyPatchCategory("Late")]
[HarmonyPatch]
internal static class Patch_LoadMods
{
    public static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(MyScriptManager), "LoadData");
        yield return AccessTools.Method(typeof(MyLocalizationSessionComponent), "BeforeStart");
    }

    public static IEnumerable<CodeInstruction> Transpiler(
        IEnumerable<CodeInstruction> instructions,
        ILGenerator generator
    )
    {
        var getter = AccessTools.PropertyGetter(typeof(MySession), nameof(MySession.Mods));
        var apiGetter = AccessTools.PropertyGetter(typeof(IMySession), nameof(IMySession.Mods));
        LocalBuilder mods = generator.DeclareLocal(typeof(List<ModItem>));

        foreach (CodeInstruction ci in instructions)
        {
            yield return ci;
            if (ci.Calls(getter) || ci.Calls(apiGetter))
            {
                yield return new CodeInstruction(OpCodes.Ldloca, mods);
                yield return CodeInstruction.Call(typeof(Patch_LoadMods), nameof(GetMods));
            }
        }
    }

    private static List<ModItem> GetMods(List<ModItem> world, ref List<ModItem> mods) =>
        mods ??= ModPluginExtensions.GetMods(world);
}
