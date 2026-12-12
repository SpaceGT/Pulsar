using Pulsar.Shared;
using Pulsar.Shared.Data;
using Sandbox.Graphics.GUI;

namespace Pulsar.Legacy.Extensions;

internal static class PrebuiltPluginExtensions
{
    public static void Show(this PrebuiltPlugin prebuiltPlugin)
    {
        Tools.ShowInFileManager(prebuiltPlugin.Dll);
    }

    public static void GetDescriptionText(MyGuiControlMultilineText textbox)
    {
        textbox.Visible = false;
        textbox.Clear();
    }
}
