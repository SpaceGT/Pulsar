using System;
using Keen.Game2.Client.UI.Library;
using Pulsar.Modern.Patch;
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
            Patch_SpawnPulsarServices.CoreScene.Single<SharedUIComponent>().OpenUrl(url.AbsoluteUri);
    }
}
