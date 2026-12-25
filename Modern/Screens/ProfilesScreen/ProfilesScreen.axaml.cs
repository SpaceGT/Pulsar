using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Views;

namespace Pulsar.Modern.Screens.ProfilesScreen;

[NeedsWindowStyles]
[ViewFor(typeof(ProfilesScreenViewModel))]
internal partial class ProfilesScreen : ScreenView
{
    public ProfilesScreen()
    {
        InitializeComponent();
    }

    private void ProfileItem_PointerPressed(object sender, PointerPressedEventArgs e)
    {
        ScreenTools.PlayClickSound((Control)sender);

        if (e.ClickCount > 1 && DataContext is ProfilesScreenViewModel vm)
            vm.LoadAndClose();
    }

    private void UserControl_PointerPressed(object sender, PointerPressedEventArgs e)
    {
        if (
            e.Source is Visual visual
            && (
                visual.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not null
                || visual.FindAncestorOfType<Button>(includeSelf: true) is not null
            )
        )
            return;

        if (DataContext is ProfilesScreenViewModel vm)
            vm.SelectedProfile = null;
    }
}
