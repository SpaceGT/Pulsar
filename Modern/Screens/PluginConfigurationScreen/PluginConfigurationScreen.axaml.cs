using Avalonia.Controls;
using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;

namespace Pulsar.Modern.Screens.PluginConfigurationScreen;

[NeedsWindowStyles]
internal partial class PluginConfigurationScreen : ScreenView
{
    private readonly PluginCardPressTracker _pressTracker;

    public PluginConfigurationScreen()
    {
        InitializeComponent();
        _pressTracker = new PluginCardPressTracker(this);
    }

    private void PluginItem_PointerPressed(object sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (((Border)sender).DataContext is not PluginViewModel pluginVM)
            return;

        ScreenTools.PlayClickSound((Control)sender);

        pluginVM.TryOpenSettingsScreen();
    }
}
