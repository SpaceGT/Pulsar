using Keen.Game2.Client.UI.Library;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Extensions;

internal static class PluginDataExtensions
{
    public static void Show(this PluginData pluginData, SharedUIComponent sharedUI)
    {
        if (pluginData is FolderPlugin folderPlugin)
            folderPlugin.Show();
        else if (pluginData is PrebuiltPlugin prebuiltPlugin)
            prebuiltPlugin.Show(sharedUI);
        else if (pluginData is GitPlugin gitPlugin)
            gitPlugin.Show(sharedUI);
        else if (pluginData is ModPlugin modPlugin)
            modPlugin.Show(sharedUI);
    }
}
