using Avalonia.Controls;
using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;
using static Pulsar.Modern.Screens.SourcesScreen.AddSourceScreen.AddSourceScreenViewModel;

namespace Pulsar.Modern.Screens.SourcesScreen;

[NeedsWindowStyles]
internal partial class SourcesScreen : ScreenView
{
    private Control selectedHubControl;
    private Control selectedPluginControl;
    private Control selectedModPluginControl;

    public SourcesScreen()
    {
        InitializeComponent();

        HubType.Items.Add("Hub (Remote)");
        HubType.Items.Add("Hub (Local)");
        HubType.SelectionChanged += (x, e) =>
            ToolTip.SetTip(AddHubButton, "Add " + HubType.SelectedItem);
        HubType.SelectedIndex = 0;

        PluginType.Items.Add("Git Repo (Remote)");
        PluginType.Items.Add("Git Repo (Local)");
        PluginType.Items.Add("Prebuilt (Remote)");
        PluginType.Items.Add("Prebuilt (Local)");
        PluginType.Items.Add("Folder (Local)");
        PluginType.SelectionChanged += (x, e) =>
            ToolTip.SetTip(AddPluginButton, "Add " + PluginType.SelectedItem);
        PluginType.SelectedIndex = 0;
    }

    private void AddHubButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var vm = (SourcesScreenViewModel)DataContext;
        if (HubType.SelectedIndex == 0)
            vm.OpenAddSourceScreen(SourceType.Hub);
        else
            vm.AddLocalHub();
    }

    private void AddPluginButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var vm = (SourcesScreenViewModel)DataContext;
        switch (PluginType.SelectedIndex)
        {
            case 0:
                vm.OpenAddSourceScreen(SourceType.RemoteGit);
                break;
            case 1:
                vm.OpenAddSourceScreen(SourceType.LocalGit);
                break;
            case 2:
                vm.OpenAddSourceScreen(SourceType.RemotePrebuilt);
                break;
            case 3:
                vm.AddCompiledPlugin();
                break;
            case 4:
                vm.AddDevFolder();
                break;
        }
    }

    private void AddModSourceButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ((SourcesScreenViewModel)DataContext).OpenAddSourceScreen(SourceType.Mod);
    }

    private void HubItem_PointerPressed(object sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (selectedHubControl != null)
            ((IPseudoClasses)selectedHubControl.Classes).Remove(":selected");

        selectedHubControl = (Control)sender;
        ((IPseudoClasses)selectedHubControl.Classes).Add(":selected");

        ScreenTools.PlayClickSound((Control)sender);

        if (e.ClickCount > 1)
        {
            ((SourcesScreenViewModel)DataContext).OpenDetailsScreen(
                (SourceViewModel)selectedHubControl.DataContext
            );
        }
    }

    private void PluginSourceItem_PointerPressed(
        object sender,
        Avalonia.Input.PointerPressedEventArgs e
    )
    {
        if (selectedPluginControl != null)
            ((IPseudoClasses)selectedPluginControl.Classes).Remove(":selected");

        selectedPluginControl = (Control)sender;
        ((IPseudoClasses)selectedPluginControl.Classes).Add(":selected");

        ScreenTools.PlayClickSound((Control)sender);

        if (e.ClickCount > 1)
        {
            ((SourcesScreenViewModel)DataContext).OpenDetailsScreen(
                (SourceViewModel)selectedPluginControl.DataContext
            );
        }
    }

    private void ModItem_PointerPressed(object sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (selectedModPluginControl != null)
            ((IPseudoClasses)selectedModPluginControl.Classes).Remove(":selected");

        selectedModPluginControl = (Control)sender;
        ((IPseudoClasses)selectedModPluginControl.Classes).Add(":selected");

        ScreenTools.PlayClickSound((Control)sender);

        if (e.ClickCount > 1)
        {
            ((SourcesScreenViewModel)DataContext).OpenDetailsScreen(
                (SourceViewModel)selectedModPluginControl.DataContext
            );
        }
    }

    private void HubItemCheckbox_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is CheckBox checkBox)
        {
            ((SourcesScreenViewModel)DataContext).ModifySource(
                (SourceViewModel)checkBox.DataContext,
                (bool)checkBox.IsChecked,
                false
            );
        }
    }

    private void PluginSourceItemCheckBox_Click(
        object sender,
        Avalonia.Interactivity.RoutedEventArgs e
    )
    {
        if (sender is CheckBox checkBox)
        {
            ((SourcesScreenViewModel)DataContext).ModifySource(
                (SourceViewModel)checkBox.DataContext,
                (bool)checkBox.IsChecked,
                false
            );
        }
    }

    private void ModSourceCheckbox_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is CheckBox checkBox)
        {
            ((SourcesScreenViewModel)DataContext).ModifySource(
                (SourceViewModel)checkBox.DataContext,
                (bool)checkBox.IsChecked,
                false
            );
        }
    }

    private void ApplyButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ((SourcesScreenViewModel)DataContext).ApplyChanges();
        Dispose();
    }

    private void RefreshButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ((SourcesScreenViewModel)DataContext).RefreshSources();
    }

    private void CancelButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Dispose();
    }
}
