using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;

namespace Pulsar.Modern.Screens.SourcesScreen.SourceInfoScreen;

[NeedsWindowStyles]
internal partial class SourceInfoScreen : ScreenView
{
    public SourceInfoScreen()
    {
        InitializeComponent();
    }

    private void CancelButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Dispose();
    }

    private void RemoveButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ((SourceInfoScreenViewModel)DataContext).ConfirmRemoveSource(Dispose);
    }
}
