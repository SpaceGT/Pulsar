using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Views;

namespace Pulsar.Modern.Screens.PluginDetailsScreen;

[NeedsWindowStyles]
[ViewFor(typeof(PluginDetailsScreenViewModel))]
internal partial class PluginDetailsScreen : ScreenView
{
    public PluginDetailsScreen()
    {
        InitializeComponent();
    }
}
