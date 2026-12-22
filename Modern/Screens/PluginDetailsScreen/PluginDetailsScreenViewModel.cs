using System;
using System.Collections.Generic;
using System.Linq;
using Keen.VRage.UI.Screens;
using Pulsar.Modern.Extensions;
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

    public IReadOnlyList<string> AlternateVersions { get; }

    public string SelectedVersion
    {
        get => Plugin.PluginConfig?.SelectedVersion;
        set
        {
            if (Plugin.PluginConfig is not null)
                Plugin.PluginConfig.SelectedVersion = value;
        }
    }

    public PluginDetailsScreenViewModel(PluginViewModel plugin, Action onScreenClose = null)
    {
        this.onScreenClose = onScreenClose;

        KeepsOtherScreensVisible = false;
        AllowsInputBelowUI = false;
        AllowsInputFromLowerScreens = false;

        Plugin = plugin;
        AlternateVersions =
            plugin.PluginData is GitPlugin { AlternateVersions: { } versions }
                ? versions.Select(v => v.Name).ToArray()
                : [];

        InitializeInputContext();
    }

    public void Cancel() => SignalWantsClose();

    public void ShowMoreInfo() => Plugin.PluginData.Show();

    public void OpenSettings() => Plugin.TryOpenSettingsScreen();

    public void Upvote() => Plugin.TryVote(1);

    public void Downvote() => Plugin.TryVote(-1);

    public override void OnDispose()
    {
        base.OnDispose();
        onScreenClose?.Invoke();
    }
}
