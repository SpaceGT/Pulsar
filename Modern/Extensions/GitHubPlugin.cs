using Pulsar.Modern.Screens;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Extensions;

internal static class GitHubPluginExtensions
{
    public static void Show(this GitHubPlugin gitHubPlugin)
    {
        if (gitHubPlugin.WebUrl is not null)
            ScreenTools.GetSharedUIComponent().OpenUrl(gitHubPlugin.WebUrl);
    }
}
