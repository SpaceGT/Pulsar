using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using Keen.VRage.UI.AvaloniaInterface.Services;
using Keen.VRage.UI.Screens;
using Pulsar.Shared;

namespace Pulsar.Modern.Screens.SourcesScreen.AddSourceScreen;

[NeedsWindowStyles]
internal partial class AddSourceScreen : ScreenView
{
    public AddSourceScreen()
    {
        InitializeComponent();

        switch (((AddSourceScreenViewModel)DataContext).Type)
        {
            case AddSourceScreenViewModel.SourceType.Hub:
                AddHubControls();
                break;
            case AddSourceScreenViewModel.SourceType.RemoteGit:
                AddRemoteGitControls();
                break;
            case AddSourceScreenViewModel.SourceType.LocalGit:
                AddLocalGitControls();
                break;
            case AddSourceScreenViewModel.SourceType.RemotePrebuilt:
                AddRemotePrebuiltControls();
                break;
            case AddSourceScreenViewModel.SourceType.Mod:
                AddModControls();
                break;
        }
    }

    private void AddButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (!((AddSourceScreenViewModel)DataContext).AddSource())
        {
            ((AddSourceScreenViewModel)DataContext).ShowMissingRequiredInfoDialog();
        }
        else
        {
            Dispose();
        }
    }

    private void CancelButton_Click(object sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Dispose();
    }

    private void AddHubControls()
    {
        AddInputField("Name", nameof(AddSourceScreenViewModel.DisplayName));
        AddInputField("Repository", nameof(AddSourceScreenViewModel.Repository));
        AddInputField("Revision", nameof(AddSourceScreenViewModel.Revision), "main");
    }

    private void AddRemoteGitControls()
    {
        AddInputField("Repository", nameof(AddSourceScreenViewModel.Repository));
        AddInputField("Revision", nameof(AddSourceScreenViewModel.Revision), "main");
        AddInputField(
            "Metadata File",
            nameof(AddSourceScreenViewModel.MetadataFile),
            "PluginHub.xml"
        );
    }

    private void AddLocalGitControls()
    {
        Button browse = new()
        {
            Content = "Browse",
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch,
            Margin = new Thickness(8, 8, 0, 0),
        };
        TextBox folder = AddInputField(
            "Repository Folder",
            nameof(AddSourceScreenViewModel.Repository),
            browse: browse
        );
        browse.Click += (x, e) =>
            Tools.OpenFolderDialog("Open a Git repository", path => folder.Text = path);
        AddInputField("Revision", nameof(AddSourceScreenViewModel.Revision), "HEAD");
        AddInputField(
            "Metadata File",
            nameof(AddSourceScreenViewModel.MetadataFile),
            "PluginHub.xml"
        );
    }

    private void AddRemotePrebuiltControls()
    {
        AddInputField("Download URL", nameof(AddSourceScreenViewModel.Url));
        AddInputField("SHA-256 (optional)", nameof(AddSourceScreenViewModel.Sha256));
    }

    private void AddModControls()
    {
        AddInputField("Name", nameof(AddSourceScreenViewModel.DisplayName));
        AddInputField("Workshop ID", nameof(AddSourceScreenViewModel.SteamId));
    }

    private TextBox AddInputField(
        string name,
        string propertyName,
        string defaultText = "",
        Button browse = null
    )
    {
        TextBlock inputName = new()
        {
            Text = name,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 16, 0, 0),
            FontSize = 18,
            FontWeight = FontWeight.Normal,
            Foreground = Brushes.White,
        };

        ControlsPanel.Children.Add(inputName);

        TextBox inputBox = new()
        {
            Text = defaultText,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 8, 0, 0),
            MinHeight = 55.5,
        };

        inputBox[!TextBox.TextProperty] = new Binding(propertyName);

        if (browse is null)
            ControlsPanel.Children.Add(inputBox);
        else
        {
            DockPanel panel = new();
            DockPanel.SetDock(browse, Dock.Right);
            panel.Children.Add(browse);
            panel.Children.Add(inputBox);
            ControlsPanel.Children.Add(panel);
        }

        return inputBox;
    }
}
