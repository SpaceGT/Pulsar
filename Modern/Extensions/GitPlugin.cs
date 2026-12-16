using System;
using Pulsar.Modern.Screens;
using Pulsar.Shared;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Extensions;

internal static class GitPluginExtensions
{
    public static void Show(this GitPlugin gitPlugin)
    {
        if (gitPlugin.GetRepositoryLink() is not Uri url)
            return;

        if (url.IsFile)
            Tools.ShowInFileManager(url.LocalPath);
        else
            ScreenTools.GetSharedUIComponent().OpenUrl(url.AbsoluteUri);
    }
}
