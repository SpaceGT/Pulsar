using Pulsar.Shared.Data;

namespace Pulsar.Modern.Extensions;

internal static class PluginDataExtensions
{
    public static void Show(this PluginData pluginData)
    {
        if (pluginData is FolderPlugin folderPlugin)
            folderPlugin.Show();
        else if (pluginData is PrebuiltPlugin prebuiltPlugin)
            prebuiltPlugin.Show();
        else if (pluginData is GitPlugin gitPlugin)
            gitPlugin.Show();
        else if (pluginData is ModPlugin modPlugin)
            modPlugin.Show();
    }
}
