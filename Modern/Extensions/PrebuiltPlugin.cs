using System;
using Keen.Game2.Client.UI.Library;
using Pulsar.Shared;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Extensions;

internal static class PrebuiltPluginExtensions
{
    public static void Show(this PrebuiltPlugin prebuiltPlugin, SharedUIComponent sharedUI)
    {
        if (prebuiltPlugin.IsLocal)
            Tools.ShowInFileManager(prebuiltPlugin.Dll);
        else if (prebuiltPlugin.DownloadUrl is Uri url)
            sharedUI.OpenUrl(url.AbsoluteUri);
    }
}
