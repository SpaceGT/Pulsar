using System;
using Avalonia.Controls;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Screens.PluginDetailsScreen.Controls;

internal partial class GithubPluginControls : UserControl
{
    public GithubPluginControls()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (DataContext is not PluginDetailsScreenViewModel model)
            return;

        if (model.Plugin.PluginData is not GitPlugin { AlternateVersions: { } versions })
            return;

        foreach (var item in versions)
        {
            VersionSelectorBox.Items.Add(item.Name);
            if (item.Name == model.Plugin.PluginConfig?.SelectedVersion)
                VersionSelectorBox.SelectedItem = item.Name;
        }
    }

    private void VersionSelectorBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var model = (PluginDetailsScreenViewModel)DataContext;
        model.Plugin.PluginConfig?.SelectedVersion = (string)VersionSelectorBox.SelectedItem;
    }
}
