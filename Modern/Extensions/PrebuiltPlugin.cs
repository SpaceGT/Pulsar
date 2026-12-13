using Pulsar.Shared;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Extensions;

internal static class PrebuiltPluginExtensions
{
    public static void Show(this PrebuiltPlugin prebuiltPlugin)
    {
        Screens.ScreenTools.BrowseFolder(prebuiltPlugin.FriendlyName, System.IO.Path.GetDirectoryName(prebuiltPlugin.Dll));
    }
}
