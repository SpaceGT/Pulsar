using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Pulsar.Legacy.Extensions;
using Sandbox.Game.World;
using ModItem = VRage.Game.MyObjectBuilder_Checkpoint.ModItem;

namespace Pulsar.Legacy.Patch;

[HarmonyPatchCategory("Late")]
[HarmonyPatch(typeof(MyScriptManager), "LoadData")]
internal static class Patch_MyScriptManager
{
    public static IEnumerable<CodeInstruction> Transpiler(
        IEnumerable<CodeInstruction> instructions,
        ILGenerator generator
    )
    {
        MethodInfo getter = AccessTools.PropertyGetter(typeof(MySession), nameof(MySession.Mods));
        LocalBuilder mods = generator.DeclareLocal(typeof(List<ModItem>));

        foreach (CodeInstruction ci in instructions)
        {
            yield return ci;
            if (ci.Calls(getter))
            {
                yield return new CodeInstruction(OpCodes.Ldloca, mods);
                yield return CodeInstruction.Call(typeof(Patch_MyScriptManager), nameof(GetMods));
            }
        }
    }

    private static List<ModItem> GetMods(List<ModItem> world, ref List<ModItem> mods) =>
        mods ??= ModPluginExtensions.GetMods(world);
}
