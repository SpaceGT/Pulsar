using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using Keen.Game2.Client.UI.Library.Dialogs.OneOptionDialog;
using Keen.Game2.Client.UI.Library.Dialogs.TwoOptionsDialog;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Library.UI;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Shared.ViewModels;
using Keen.Game2.Client.UI.Library;
using Pulsar.Modern.Screens.SourcesScreen.AddSourceScreen;
using Pulsar.Modern.Screens.SourcesScreen.SourceInfoScreen;
using Pulsar.Protocol.Interface;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Screens.SourcesScreen;

internal partial class SourcesScreenViewModel : ScreenViewModel
{
    public ObservableCollection<SourceViewModel> HubSources { get; private set; } = [];
    public bool HubSourcesEmpty => HubSources.Count == 0;
    public ObservableCollection<SourceViewModel> PluginSources { get; private set; } = [];
    public bool PluginSourcesEmpty => PluginSources.Count == 0;
    public ObservableCollection<SourceViewModel> ModSources { get; private set; } = [];
    public bool ModSourcesEmpty => ModSources.Count == 0;

    public IReadOnlyList<string> HubTypes { get; } = ["Hub (Remote)", "Hub (Local)"];
    public IReadOnlyList<string> PluginTypes { get; } =
    [
        "Git Repo (Remote)",
        "Git Repo (Local)",
        "Prebuilt (Remote)",
        "Prebuilt (Local)",
        "Folder (Local)",
    ];

    [Notify]
    [NotifyAlso(nameof(AddHubTooltip))]
    private int _selectedHubTypeIndex;

    [Notify]
    [NotifyAlso(nameof(AddPluginTypeTooltip))]
    private int _selectedPluginTypeIndex;

    public string AddHubTooltip =>
        SelectedHubTypeIndex >= 0 && SelectedHubTypeIndex < HubTypes.Count
            ? "Add " + HubTypes[SelectedHubTypeIndex]
            : string.Empty;

    public string AddPluginTypeTooltip =>
        SelectedPluginTypeIndex >= 0 && SelectedPluginTypeIndex < PluginTypes.Count
            ? "Add " + PluginTypes[SelectedPluginTypeIndex]
            : string.Empty;

    [Notify]
    private SourceViewModel _selectedHub;

    [Notify]
    private SourceViewModel _selectedPluginSource;

    [Notify]
    private SourceViewModel _selectedModSource;

    private SourcesConfig sourcesConfig;
    [Service]
    private readonly SharedUIComponent _sharedUI;
    private readonly IViewModelFactory _viewModelFactory;
    private readonly Action onScreenClose;

    public SourcesScreenViewModel(
        SourcesConfig config,
        IViewModelFactory factory,
        Action onScreenClose = null
    )
        : base(factory)
    {
        _viewModelFactory = factory;
        KeepsOtherScreensVisible = false;
        AllowsInputBelowUI = false;
        AllowsInputFromLowerScreens = false;

        HubSources.CollectionChanged += (object sender, NotifyCollectionChangedEventArgs e) =>
            OnPropertyChanged(nameof(HubSourcesEmpty));
        PluginSources.CollectionChanged += (object sender, NotifyCollectionChangedEventArgs e) =>
            OnPropertyChanged(nameof(PluginSourcesEmpty));
        ModSources.CollectionChanged += (object sender, NotifyCollectionChangedEventArgs e) =>
            OnPropertyChanged(nameof(ModSourcesEmpty));

        sourcesConfig = config;

        this.onScreenClose = onScreenClose;

        RefreshSourcesLists();

        InitializeInputContext();
    }

    public override void OnDispose()
    {
        base.OnDispose();
        onScreenClose?.Invoke();
    }

    public void Cancel() => SignalWantsClose();

    public void ApplyAndClose()
    {
        ApplyChanges();
        SignalWantsClose();
    }

    public void AddSelectedHub()
    {
        if (SelectedHubTypeIndex == 0)
            OpenAddSourceScreen(AddSourceScreenViewModel.SourceType.Hub);
        else
            AddLocalHub();
    }

    public void AddSelectedPlugin()
    {
        switch (SelectedPluginTypeIndex)
        {
            case 0:
                OpenAddSourceScreen(AddSourceScreenViewModel.SourceType.RemoteGit);
                break;
            case 1:
                OpenAddSourceScreen(AddSourceScreenViewModel.SourceType.LocalGit);
                break;
            case 2:
                OpenAddSourceScreen(AddSourceScreenViewModel.SourceType.RemotePrebuilt);
                break;
            case 3:
                AddCompiledPlugin();
                break;
            case 4:
                AddDevFolder();
                break;
        }
    }

    public void AddModSource() => OpenAddSourceScreen(AddSourceScreenViewModel.SourceType.Mod);

    public void RefreshSources()
    {
        ConfigManager.Instance.List.RefreshSources();

        sourcesConfig.Save();

        foreach (SourceViewModel source in HubSources.Concat(PluginSources))
            source.Refresh();
    }

    public void ApplyChanges()
    {
        List<Source> sources = [];
        foreach (SourceViewModel source in HubSources.Concat(PluginSources).Concat(ModSources))
        {
            source.Config.Enabled = source.IsEnabled;
            sources.Add(source.Config);
        }

        sourcesConfig.SetSources(sources);
        ConfigManager.Instance.List.UpdateRemoteList(force: true);
        ConfigManager.Instance.List.UpdateLocalList();
        sourcesConfig.Save();

        RefreshSourcesLists();
    }

    private void RefreshSourcesLists()
    {
        HubSources.Clear();
        PluginSources.Clear();
        ModSources.Clear();

        foreach (Source source in sourcesConfig.GetSources())
        {
            SourceViewModel vm = new(source);
            GetSourceList(vm).Add(vm);
        }
    }

    private ObservableCollection<SourceViewModel> GetSourceList(SourceViewModel vm)
    {
        if (vm.IsHub)
            return HubSources;

        return vm.IsPlugin ? PluginSources : ModSources;
    }

    public void ModifySource(SourceViewModel vm, bool enabled, bool remove)
    {
        vm.IsEnabled = enabled;
        var sources = GetSourceList(vm);

        if (remove)
            sources.Remove(vm);
        else if (!sources.Contains(vm))
            sources.Add(vm);
    }

    public void OpenDetailsScreen(SourceViewModel vm)
    {
        _sharedUI.CreateScreen<SourceInfoScreen.SourceInfoScreen>(
                new SourceInfoScreenViewModel(this, vm, _viewModelFactory),
                true
            );
    }

    public void OpenAddSourceScreen(AddSourceScreenViewModel.SourceType sourceType)
    {
        _sharedUI.CreateScreen<AddSourceScreen.AddSourceScreen>(
                new AddSourceScreenViewModel(this, sourceType, _viewModelFactory),
                true
            );
    }

    public void AddLocalHub()
    {
        Tools.OpenFolderDialog(
            "Open a local plugin hub folder",
            (folder) =>
            {
                folder = Path.GetFullPath(folder);
                bool exists = HubSources.Any(p =>
                    p.Config is LocalHubSource localHub && Tools.PathsEqual(localHub.Folder, folder)
                );
                if (exists)
                {
                    var definition = ScreenTools.GetDefaultOkDialog();
                    definition.Title = ScreenTools.GetKeyFromString("Pulsar");
                    definition.Content = ScreenTools.GetKeyFromString(
                        $"That local hub already exists!"
                    );

                    _sharedUI.ShowDialog(new OneOptionDialogViewModel(definition));
                    return;
                }

                LocalHubSource hub = new()
                {
                    Name = new DirectoryInfo(folder).Name,
                    Folder = folder,
                    Enabled = true,
                };

                ModifySource(new(hub), true, false);
            }
        );
    }

    public void AddDevFolder()
    {
        Tools.OpenFolderDialog("Open a development folder", PromptDevFolderFile);
    }

    private void PromptDevFolderFile(string folder)
    {
        folder = Path.GetFullPath(folder);

        if (
            PluginSources.Any(source =>
                source.Config is FolderSource local && Tools.PathsEqual(local.Folder, folder)
            )
        )
        {
            var definition = ScreenTools.GetDefaultOkDialog();
            definition.Title = ScreenTools.GetKeyFromString("Pulsar");
            definition.Content = ScreenTools.GetKeyFromString(
                $"That development folder already exists!"
            );

            _sharedUI.ShowDialog(new OneOptionDialogViewModel(definition));
            return;
        }

        var filePrompt = ScreenTools.GetDefaultYesNoDialog();
        filePrompt.Title = ScreenTools.GetKeyFromString("Pulsar");
        filePrompt.Content = ScreenTools.GetKeyFromString("Select a plugin data file?");

        _sharedUI.ShowDialog(
                new TwoOptionsDialogViewModel(filePrompt)
                {
                    ConfirmAction = () => OpenDevFolderFile(folder),
                    CancelAction = () => AddDevFolder(folder),
                }
            );
    }

    private void OpenDevFolderFile(string folder)
    {
        Tools.OpenFileDialog(
            "Open a plugin data file",
            folder,
            [new FilePickerFilter { Name = "XML files (*.xml)", Patterns = ["*.xml"] }],
            (file) => AddDevFolder(folder, file)
        );
    }

    private void AddDevFolder(string folder, string file = null)
    {
        file = Tools.GetRelativePath(folder, file) ?? file;

        FolderSource plugin = new()
        {
            Name = new DirectoryInfo(folder).Name,
            Folder = folder,
            File = file,
            Enabled = true,
        };

        ModifySource(new(plugin), true, false);
    }

    public void AddCompiledPlugin()
    {
        Tools.OpenFileDialog(
            "Open a plugin DLL",
            null,
            [new FilePickerFilter { Name = "DLL files (*.dll)", Patterns = ["*.dll"] }],
            AddCompiledPlugin
        );
    }

    private void AddCompiledPlugin(string file)
    {
        file = Path.GetFullPath(file);
        string error = PrebuiltPlugin.ValidateFile(file, out string name);

        if (PluginSources.Any(x => x.Config is LocalPrebuiltSource local && local.Name == name))
            error ??= "This source already exists in the list.";

        if (error is not null)
        {
            var definition = ScreenTools.GetDefaultOkDialog();
            definition.Title = ScreenTools.GetKeyFromString("Source Error");
            definition.Content = ScreenTools.GetKeyFromString(error);
            definition.ConfirmOption = ScreenTools.GetKeyFromString("Ok");

            _sharedUI.ShowDialog(new OneOptionDialogViewModel(definition));
            return;
        }

        LocalPrebuiltSource source = new()
        {
            Name = name,
            File = file,
            Enabled = true,
        };

        ModifySource(new(source), true, false);
    }

    public void AddRemoteHub(RemoteHubSource source)
    {
        if (HubSources.Any(x => x.Config is RemoteHubSource hub && hub.Repo == source.Repo))
        {
            var definition = ScreenTools.GetDefaultOkDialog();
            definition.Title = ScreenTools.GetKeyFromString("Source Error");
            definition.Content = ScreenTools.GetKeyFromString(
                $"This source already exists in the list."
            );
            definition.ConfirmOption = ScreenTools.GetKeyFromString("Ok");

            _sharedUI.ShowDialog(new OneOptionDialogViewModel(definition));
        }
        else
        {
            ModifySource(new(source), true, false);
        }
    }

    public void AddRemoteGit(RemoteGitSource source)
    {
        if (PluginSources.Any(x => x.Config is RemoteGitSource git && git.Repo == source.Repo))
        {
            var definition = ScreenTools.GetDefaultOkDialog();
            definition.Title = ScreenTools.GetKeyFromString("Source Error");
            definition.Content = ScreenTools.GetKeyFromString(
                $"This source already exists in the list."
            );
            definition.ConfirmOption = ScreenTools.GetKeyFromString("Ok");

            _sharedUI.ShowDialog(new OneOptionDialogViewModel(definition));
        }
        else
        {
            ModifySource(new(source), true, false);
        }
    }

    public void AddLocalGit(LocalGitSource source)
    {
        if (
            PluginSources.Any(x =>
                x.Config is LocalGitSource git && Tools.PathsEqual(git.Folder, source.Folder)
            )
        )
        {
            var definition = ScreenTools.GetDefaultOkDialog();
            definition.Title = ScreenTools.GetKeyFromString("Source Error");
            definition.Content = ScreenTools.GetKeyFromString(
                $"This source already exists in the list."
            );
            definition.ConfirmOption = ScreenTools.GetKeyFromString("Ok");

            _sharedUI.ShowDialog(new OneOptionDialogViewModel(definition));
        }
        else
        {
            ModifySource(new(source), true, false);
        }
    }

    public void AddRemotePrebuilt(RemotePrebuiltSource source)
    {
        if (
            PluginSources.Any(x =>
                x.Config is RemotePrebuiltSource plugin && plugin.Url == source.Url
            )
        )
        {
            var definition = ScreenTools.GetDefaultOkDialog();
            definition.Title = ScreenTools.GetKeyFromString("Source Error");
            definition.Content = ScreenTools.GetKeyFromString(
                $"This source already exists in the list."
            );
            definition.ConfirmOption = ScreenTools.GetKeyFromString("Ok");

            _sharedUI.ShowDialog(new OneOptionDialogViewModel(definition));
        }
        else
        {
            ModifySource(new(source), true, false);
        }
    }

    public void AddMod(WorkshopSource source)
    {
        if (ModSources.Any(x => x.WorkshopId == source.ID))
        {
            var definition = ScreenTools.GetDefaultOkDialog();
            definition.Title = ScreenTools.GetKeyFromString("Source Error");
            definition.Content = ScreenTools.GetKeyFromString(
                $"This source already exists in the list."
            );
            definition.ConfirmOption = ScreenTools.GetKeyFromString("Ok");

            _sharedUI.ShowDialog(new OneOptionDialogViewModel(definition));
        }
        else
        {
            ModifySource(new(source), true, false);
        }
    }
}

