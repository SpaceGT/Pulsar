using System;
using Keen.Game2.Client.UI.Library;
using Pulsar.Modern.Patch;
using Pulsar.Modern.Screens;
using Pulsar.Shared;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Extensions;

internal static class PrebuiltPluginExtensions
{
    public static void Show(this PrebuiltPlugin prebuiltPlugin)
    {
        if (prebuiltPlugin.IsLocal)
            Tools.ShowInFileManager(prebuiltPlugin.Dll);
        else if (prebuiltPlugin.DownloadUrl is Uri url)
            Patch_SpawnPulsarServices.CoreScene.Single<SharedUIComponent>().OpenUrl(url.AbsoluteUri);
    }
}
