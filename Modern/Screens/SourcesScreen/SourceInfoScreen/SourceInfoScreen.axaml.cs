using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Views;

namespace Pulsar.Modern.Screens.SourcesScreen.SourceInfoScreen;

[NeedsWindowStyles]
[ViewFor(typeof(SourceInfoScreenViewModel))]
internal partial class SourceInfoScreen : ScreenView
{
    public SourceInfoScreen()
    {
        InitializeComponent();
    }
}
