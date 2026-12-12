using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Keen.Game2;
using Pulsar.Modern.Loader;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Patch;

[HarmonyPatchCategory("Early")]
[HarmonyPatch(typeof(Keen.Game2.Game2), "CreateEngine")]
internal class Patch_UpdateMods
{
    private static void Postfix()
    {
        PluginList list = ConfigManager.Instance.List;
        Profile current = ConfigManager.Instance.Profiles.Current;
        IEnumerable<ulong> steamIDs = list.GetModPlugins(current, []).Select(x => x.WorkshopId);
        SteamMods.Update(steamIDs);
    }
}
