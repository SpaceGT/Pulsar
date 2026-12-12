using Pulsar.Shared;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Extensions;

internal static class FolderPluginExtensions
{
    public static void Show(this FolderPlugin folderPlugin)
    {
        Tools.ShowInFileManager(folderPlugin.Folder);
    }
}
