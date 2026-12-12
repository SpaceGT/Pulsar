using Pulsar.Shared;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Extensions;

internal static class PrebuiltPluginExtensions
{
    public static void Show(this PrebuiltPlugin prebuiltPlugin)
    {
        Tools.ShowInFileManager(prebuiltPlugin.Dll);
    }
}
