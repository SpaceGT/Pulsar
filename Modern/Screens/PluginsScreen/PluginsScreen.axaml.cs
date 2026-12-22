using Avalonia.Controls;
using Avalonia.Input;
using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Views;
using Pulsar.Modern.Loader;
using Pulsar.Modern.Screens.AddPluginScreen;
using Pulsar.Modern.Screens.PluginDetailsScreen;
using Pulsar.Modern.Screens.ProfilesScreen;
using Pulsar.Modern.Screens.SourcesScreen;
using Pulsar.Modern.Screens.SourcesScreen.SourceWarningScreen;
using Pulsar.Shared;
using Pulsar.Shared.Arguments;
using Pulsar.Shared.Stats;
using Pulsar.Shared.Stats;
using Pulsar.Shared.Stats;

namespace Pulsar.Modern.Screens.PluginsScreen;

[NeedsWindowStyles]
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
