using Keen.VRage.UI.Screens;
using Keen.VRage.Library.UI;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Screens.SourcesScreen;

internal partial class SourceViewModel(Source config) : AttachedViewModel
{
    public Source Config => config;
    public string Name => config.Name;
    public bool IsEnabled { get; set; } = config.Enabled;
    public bool IsHub => config is RemoteHubSource or LocalHubSource;
    public bool IsPlugin => !IsHub && config is not WorkshopSource;
    public bool IsTrusted =>
        config switch
        {
            RemoteHubSource hub => hub.Trusted,
            RemoteGitSource git => git.Trusted,
            RemotePrebuiltSource plugin => plugin.Trusted,
            _ => false,
        };
    public ulong WorkshopId => config is WorkshopSource mod ? mod.ID : 0;

    public string LastCheckedText =>
        config switch
        {
            RemoteHubSource hub => Tools.DateToString(hub.LastCheck),
            RemoteGitSource git => Tools.DateToString(git.LastCheck),
            RemotePrebuiltSource plugin => Tools.DateToString(
                PrebuiltPlugin.GetLastCheck(plugin.Url)
            ),
            _ => "-",
        };

    // Bumped by Refresh() so the generated setter re-raises LastCheckedText.
    [Notify]
    [NotifyAlso(nameof(LastCheckedText))]
    private int _refreshVersion;

    public void Refresh() => RefreshVersion++;
}
