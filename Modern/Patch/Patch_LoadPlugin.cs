using HarmonyLib;
using Keen.VRage.Core.Plugins;
using Keen.VRage.Library.Reflection;
using Keen.VRage.Library.Utils;
using System;
using System.Collections.Generic;

namespace Pulsar.Modern.Patch;

[HarmonyPatchCategory("Early")]
[HarmonyPatch(typeof(PluginHost), MethodType.Constructor, [typeof(string[])])]
internal class Patch_LoadPlugin
{
    public static List<Type> PluginsToLoad = [];

    public static void Postfix(PluginHost __instance)
    {
        foreach (var plugin in PluginsToLoad)
        {
            // Same as the game's PluginHost, needed to find the plugin's DCS components
            Singleton<MetadataManager>.Instance.PushContext(plugin.Assembly);
            __instance.Add(plugin);
        }
    }
}
