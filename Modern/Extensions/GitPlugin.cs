using Pulsar.Modern.Screens;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Extensions;

internal static class GitPluginExtensions
{
    public static void Show(this GitPlugin gitPlugin)
    {
        ScreenTools.GetSharedUIComponent().OpenUrl($"https://github.com/{gitPlugin.RepoId}");
    }
}
