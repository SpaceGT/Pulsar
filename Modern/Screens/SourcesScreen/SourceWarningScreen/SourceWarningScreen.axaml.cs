using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Views;

namespace Pulsar.Modern.Screens.SourcesScreen.SourceWarningScreen;

[NeedsWindowStyles]
[ViewFor(typeof(SourceWarningScreenViewModel))]
internal partial class SourceWarningScreen : ScreenView
{
    public SourceWarningScreen()
    {
        InitializeComponent();
    }
}
