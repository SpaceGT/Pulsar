using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;

namespace Pulsar.Modern.Screens.SourcesScreen.SourceWarningScreen;

[NeedsWindowStyles]
internal partial class SourceWarningScreen : ScreenView
{
    public SourceWarningScreen()
    {
        InitializeComponent();
    }

    private void CancelButton_OnClick(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Dispose();
    }

    private void AcknowledgeButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ((SourceWarningScreenViewModel)DataContext).SaveConfig();
        Dispose();
        ((SourceWarningScreenViewModel)DataContext).OnAcknowledge?.Invoke();
    }
}
