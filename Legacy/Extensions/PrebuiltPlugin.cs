using System;
using Pulsar.Shared;
using Pulsar.Shared.Data;
using Sandbox.Graphics.GUI;

namespace Pulsar.Legacy.Extensions;

internal static class PrebuiltPluginExtensions
{
    public static void Show(this PrebuiltPlugin prebuiltPlugin)
    {
        if (prebuiltPlugin.IsLocal)
            Tools.ShowInFileManager(prebuiltPlugin.Dll);
        else if (prebuiltPlugin.DownloadUrl is Uri url)
            MyGuiSandbox.OpenUrl(url.AbsoluteUri, UrlOpenMode.SteamOrExternalWithConfirm);
    }

    public static void GetDescriptionText(MyGuiControlMultilineText textbox)
    {
        textbox.Visible = false;
        textbox.Clear();
    }
}
