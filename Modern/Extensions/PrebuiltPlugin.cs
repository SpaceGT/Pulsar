using System;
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
            ScreenTools.GetSharedUIComponent().OpenUrl(url.AbsoluteUri);
    }
}
