using System;
using System.Collections.Generic;
using HarmonyLib;
using Pulsar.Legacy.Extensions;
using Pulsar.Shared;
using Sandbox.Definitions;
using VRage.Game;

namespace Pulsar.Legacy.Patch;

[HarmonyPatchCategory("Early")]
[HarmonyPatch(typeof(MyDefinitionManager), "LoadData")]
internal static class Patch_MyDefinitionManager
{
    public static void Prefix(ref List<MyObjectBuilder_Checkpoint.ModItem> mods)
    {
        try
        {
            mods = ModPluginExtensions.GetMods(mods);
        }
        catch (Exception e)
        {
            LogFile.Error("An error occured while loading client mods: " + e);
            throw;
        }
    }
}
