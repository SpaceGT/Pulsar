using Avalonia.Controls;
using Avalonia.Input;
using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;
using static Pulsar.Modern.Screens.SourcesScreen.AddSourceScreen.AddSourceScreenViewModel;

namespace Pulsar.Modern.Screens.SourcesScreen;

[NeedsWindowStyles]
internal partial class SourcesScreen : ScreenView
{
    public SourcesScreen()
    {
        InitializeComponent();
    }

    private void SourceItem_PointerPressed(object sender, PointerPressedEventArgs e)
    {
        ScreenTools.PlayClickSound((Control)sender);

        if (
            e.ClickCount > 1
            && sender is Control { DataContext: SourceViewModel sourceVm }
            && DataContext is SourcesScreenViewModel vm
        )
        {
            vm.OpenDetailsScreen(sourceVm);
        }
    }
}
