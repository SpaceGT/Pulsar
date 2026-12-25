using Avalonia.Controls;
using Avalonia.Input;
using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Views;

namespace Pulsar.Modern.Screens.PluginsScreen;

[NeedsWindowStyles]
[ViewFor(typeof(PluginsScreenViewModel))]
internal partial class PluginsScreen : ScreenView
{
    public PluginsScreen()
    {
        InitializeComponent();
    }

    private void PluginItem_PointerPressed(object sender, PointerPressedEventArgs e)
    {
        ScreenTools.PlayClickSound((Control)sender);

        if (e.ClickCount > 1 && DataContext is PluginsScreenViewModel vm)
            vm.OpenPluginDetails();
    }

    private void ModPluginItem_PointerPressed(object sender, PointerPressedEventArgs e)
    {
        ScreenTools.PlayClickSound((Control)sender);

        if (e.ClickCount > 1 && DataContext is PluginsScreenViewModel vm)
            vm.OpenModDetails();
    }
}
