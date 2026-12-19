using System.Linq;
using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;
using Pulsar.Modern.Extensions;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Screens.PluginDetailsScreen;

[NeedsWindowStyles]
internal partial class PluginDetailsScreen : ScreenView
{
    public PluginDetailsScreen()
    {
        InitializeComponent();

        TitleText.Text =
            ((PluginDetailsScreenViewModel)DataContext).Plugin.PluginData is ModPlugin
                ? "Mod Details"
                : "Plugin Details";

        if (
            ((PluginDetailsScreenViewModel)DataContext).Plugin.PluginData is GitPlugin gitPlugin
            && gitPlugin.AlternateVersions is not null
            && gitPlugin.AlternateVersions.Length > 0
        )
            GithubControls.IsVisible = true;
        else if (((PluginDetailsScreenViewModel)DataContext).Plugin.PluginData is FolderPlugin)
            LocalFolderControls.IsVisible = true;
    }

    private void CancelButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Dispose();
    }

    private void MoreInfoButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ((PluginDetailsScreenViewModel)DataContext).Plugin.PluginData.Show();
    }

    private void SettingsButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ((PluginDetailsScreenViewModel)DataContext).Plugin.TryOpenSettingsScreen();
    }

    private void UpvoteButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ((PluginDetailsScreenViewModel)DataContext).Plugin.TryVote(1);
    }

    private void DownvoteButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ((PluginDetailsScreenViewModel)DataContext).Plugin.TryVote(-1);
    }
}
