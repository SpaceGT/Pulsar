using Keen.Game2.Client.UI.Library;
using Pulsar.Modern.Patch;
using Pulsar.Modern.Screens;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Extensions;

internal static class ModPluginExtensions
{
    public static void Show(this ModPlugin modPlugin)
    {
        Patch_SpawnPulsarServices.CoreScene.Single<SharedUIComponent>()
            .OpenUrl($"https://steamcommunity.com/workshop/filedetails/?id={modPlugin.WorkshopId}");
    }
}
