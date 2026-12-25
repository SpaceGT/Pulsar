using Avalonia.Controls;
using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Views;

namespace Pulsar.Modern.Screens.AddPluginScreen;

[NeedsWindowStyles]
[ViewFor(typeof(AddPluginScreenViewModel))]
internal partial class AddPluginScreen : ScreenView
{
    private AddPluginScreenViewModel ViewModel => (AddPluginScreenViewModel)DataContext;

    public AddPluginScreen()
    {
        InitializeComponent();
    }

    // View-only behavior: jump back to the top of the list when the search text changes.
    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (PluginScrollViewer.Offset.Y != 0 && !string.IsNullOrEmpty(SearchBox.Text))
            PluginScrollViewer.ScrollToHome();
    }

    private void PluginItem_PointerPressed(object sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (((Border)sender).DataContext is not PluginViewModel pluginVM)
            return;

        ScreenTools.PlayClickSound((Control)sender);

        ViewModel.OpenPluginDetails(pluginVM);
    }
}
