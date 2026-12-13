using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Controls;
using Keen.VRage.UI.AvaloniaInterface.Services;

namespace Pulsar.Modern.Screens.FolderPickerScreen;

[NeedsWindowStyles]
public partial class FolderPickerScreen : PluginScreenBase
{
    private FolderPickerScreenViewModel ViewModel => (FolderPickerScreenViewModel)DataContext;

    public FolderPickerScreen()
    {
        InitializeComponent();
        UpdateSelectButton();
    }

    protected override void OnDataContextChanged(System.EventArgs e)
    {
        base.OnDataContextChanged(e);
        UpdateSelectButton();
    }

    private void EntryList_DoubleTapped(object sender, TappedEventArgs e)
    {
        if (EntryList.SelectedItem is not FolderEntry entry)
            return;
        if (ViewModel.Open(entry))
            Dispose();
        else
            UpdateSelectButton();
    }

    private void EntryList_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateSelectButton();

    // Folder mode picks the folder being shown, file mode picks the highlighted file.
    private void UpdateSelectButton()
    {
        if (SelectButton is null || DataContext is not FolderPickerScreenViewModel vm)
            return;
        SelectButton.IsEnabled = vm.PicksFiles
            ? EntryList.SelectedItem is FolderEntry { IsFolder: false }
            : vm.CanPickFolder;
    }

    private void SelectButton_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.PicksFiles)
        {
            if (EntryList.SelectedItem is FolderEntry entry && ViewModel.Open(entry))
                Dispose();
            return;
        }
        ViewModel.PickCurrentFolder();
        Dispose();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Dispose();

    private void CopyPathButton_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.CurrentPath != null)
            TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(ViewModel.CurrentPath);
    }
}
