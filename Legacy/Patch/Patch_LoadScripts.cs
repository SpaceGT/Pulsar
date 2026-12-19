using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Pulsar.Legacy.Extensions;
using Pulsar.Legacy.Loader;
using Pulsar.Shared;
using Sandbox.Game.World;
using VRage.Game;
using VRage.Scripting;

namespace Pulsar.Legacy.Patch;

[HarmonyPatchCategory("Late")]
[HarmonyPatch(typeof(MyScriptManager), "LoadScripts")]
internal static class Patch_LoadScripts
{
    private static readonly HashSet<string> conditionalSymbols =
        (HashSet<string>)
            AccessTools
                .Field(typeof(MyScriptCompiler), "m_conditionalCompilationSymbols")
                .GetValue(MyScriptCompiler.Static);

    public static void Prefix(MyModContext mod, out string[] __state)
    {
        __state = null;
        if (
            mod?.ModItem.IsModData() != true
            || mod.ModItem.GetModData() is not ModPluginExtensions.WorkshopItem
        )
            return;

        __state = [.. Tools.GetCompilationSymbols(trusted: true).Where(conditionalSymbols.Add)];
        Patch_Compile.Diagnostics = [];
    }

    public static void Finalizer(string[] __state)
    {
        if (__state is null)
            return;

        Patch_Compile.Diagnostics = null;
        conditionalSymbols.ExceptWith(__state);
    }

    [HarmonyPostfix]
    public static void RegisterEntityComponents(MyModContext mod)
    {
        if (mod == MyModContext.BaseGame)
            PluginLoader.Instance?.RegisterEntityComponents();
    }
}
