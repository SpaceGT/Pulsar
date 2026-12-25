using Avalonia.Controls;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Views;

namespace Pulsar.Modern.Screens.PluginConfigurationScreen;

[ViewFor(typeof(PluginConfigurationScreenViewModel))]
internal partial class PluginConfigurationScreen : ScreenView
{
    public PluginConfigurationScreen()
    {
        InitializeComponent();
    }

    private void PluginItem_PointerPressed(object sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (((Border)sender).DataContext is not PluginViewModel pluginVM)
            return;

        ScreenTools.PlayClickSound((Control)sender);

        pluginVM.TryOpenSettingsScreen();
    }
}
