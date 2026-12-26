using Keen.Game2.Client.UI.Library;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Extensions;

internal static class ModPluginExtensions
{
    public static void Show(this ModPlugin modPlugin, SharedUIComponent sharedUI)
    {
        sharedUI.OpenUrl($"https://steamcommunity.com/workshop/filedetails/?id={modPlugin.WorkshopId}");
    }
}
