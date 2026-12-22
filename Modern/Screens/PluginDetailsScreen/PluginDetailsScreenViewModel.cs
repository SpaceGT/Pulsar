using System;
using Keen.VRage.UI.Screens;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Screens.PluginDetailsScreen;

internal class PluginDetailsScreenViewModel : ScreenViewModel
{
    private readonly Action onScreenClose;
    public PluginViewModel Plugin { get; private set; }

    public string Title => Plugin.PluginData is ModPlugin ? "Mod Details" : "Plugin Details";

    public bool ShowGithubControls =>
        Plugin.PluginData is GitPlugin { AlternateVersions: { Length: > 0 } };

    public bool ShowLocalFolderControls => Plugin.PluginData is FolderPlugin;

    public PluginDetailsScreenViewModel(PluginViewModel plugin, Action onScreenClose = null)
    {
        this.onScreenClose = onScreenClose;

        KeepsOtherScreensVisible = false;
        AllowsInputBelowUI = false;
        AllowsInputFromLowerScreens = false;

        Plugin = plugin;

        InitializeInputContext();
    }

    public override void OnDispose()
    {
        base.OnDispose();
        onScreenClose?.Invoke();
    }
}
