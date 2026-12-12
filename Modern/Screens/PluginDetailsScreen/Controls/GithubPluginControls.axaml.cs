using System;
using Avalonia.Controls;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Screens.PluginDetailsScreen.Controls;

public partial class GithubPluginControls : UserControl
{
    public GithubPluginControls()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if ((PluginDetailsScreenViewModel)DataContext == null)
            return;

        if (((PluginDetailsScreenViewModel)DataContext).Plugin.PluginData is not GitPlugin)
            return;

        if (
            (
                (GitPlugin)((PluginDetailsScreenViewModel)DataContext).Plugin.PluginData
            ).AlternateVersions
            is null
        )
            return;

        foreach (
            var item in (
                (GitPlugin)((PluginDetailsScreenViewModel)DataContext).Plugin.PluginData
            ).AlternateVersions
        )
        {
            VersionSelectorBox.Items.Add(item.Name);
            if (
                item.Name
                == (
                    (GitHubPluginConfig)
                        ((PluginDetailsScreenViewModel)DataContext).Plugin.PluginConfig
                )?.SelectedVersion
            )
                VersionSelectorBox.SelectedItem = item;
        }
    }

    private void VersionSelectorBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        (
            (GitHubPluginConfig)((PluginDetailsScreenViewModel)DataContext).Plugin.PluginConfig
        )?.SelectedVersion = (string)VersionSelectorBox.SelectedItem;
    }
}
