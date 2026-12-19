using Avalonia.Controls;
using Keen.VRage.UI.Screens;

namespace Pulsar.Modern.Screens.PluginConfigurationScreen;

internal partial class PluginConfigurationScreen : ScreenView
{
    public PluginConfigurationScreen()
    {
        InitializeComponent();
    }

    private void CornerCancelButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Dispose();
    }

    private void PluginItem_PointerPressed(object sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (((Border)sender).DataContext is not PluginViewModel pluginVM)
            return;

        ScreenTools.PlayClickSound((Control)sender);

        pluginVM.TryOpenSettingsScreen();
    }
}
