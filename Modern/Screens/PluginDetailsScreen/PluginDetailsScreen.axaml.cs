using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;
using Pulsar.Modern.Extensions;

namespace Pulsar.Modern.Screens.PluginDetailsScreen;

[NeedsWindowStyles]
internal partial class PluginDetailsScreen : ScreenView
{
    public PluginDetailsScreen()
    {
        InitializeComponent();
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
