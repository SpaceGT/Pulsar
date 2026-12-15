using System;
using Pulsar.Modern.Screens;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Extensions;

internal static class GitPluginExtensions
{
    public static void Show(this GitPlugin gitPlugin)
    {
        if (gitPlugin.RepositoryUrl is Uri url)
            ScreenTools.GetSharedUIComponent().OpenUrl(url.AbsoluteUri);
    }
}
