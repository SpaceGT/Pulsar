using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using DynamicData;
using Keen.Game2.Client.UI.Library;
using Keen.Game2.Client.UI.Library.Dialogs.TwoOptionsDialog;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Library.UI;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Shared.ViewModels;
using Pulsar.Modern.Components;
using Pulsar.Modern.Patch;
using Pulsar.Modern.Screens.AddPluginScreen;
using Pulsar.Modern.Screens.PluginDetailsScreen;
using Pulsar.Modern.Screens.ProfilesScreen;
using Pulsar.Modern.Screens.SourcesScreen;
using Pulsar.Modern.Screens.SourcesScreen.SourceWarningScreen;
using Pulsar.Shared;
using Pulsar.Shared.Arguments;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;
using Pulsar.Shared.Stats;

namespace Pulsar.Modern.Screens.PluginsScreen;

internal partial class PluginsScreenViewModel : ScreenViewModel
{
    public List<PluginViewModel> Plugins { get; private set; } = [];
    public List<PluginViewModel> ModPlugins { get; private set; } = [];

    public ObservableCollection<PluginViewModel> EnabledPlugins { get; private set; } = [];
    public ObservableCollection<PluginViewModel> EnabledModPlugins { get; private set; } = [];

    [Notify]
    [NotifyAlso(nameof(CanOpenPluginSettings))]
    [NotifyAlso(nameof(CanOpenPluginDetails))]
    private PluginViewModel _selectedPlugin;

    [Notify]
    [NotifyAlso(nameof(CanOpenModDetails))]
    private PluginViewModel _selectedModPlugin;

    public bool CanOpenPluginSettings => SelectedPlugin?.HasSettingsMenu == true;
    public bool CanOpenPluginDetails => SelectedPlugin?.PluginData is not null;
    public bool CanOpenModDetails => SelectedModPlugin is not null;

    public Profile Draft { get; private set; }

    public SourcesConfig Sources => configManager.Sources;

    public bool ShowSourcesButton => Flags.Current.CustomSources;
    public bool ShowConsentBox => StatsClient.CanSend;

    public bool ConsentGiven => configManager.Core.DataHandlingConsent;

    private readonly ConfigManager configManager;
    private readonly ProfilesConfig profiles;

    private readonly PluginList pluginlist;
    private readonly IViewModelFactory _viewModelFactory;

    [Service]
    private readonly SharedUIComponent _sharedUI;

    [Service]
    private readonly PulsarGameLifecycleComponent _lifecycle;

    private PluginsScreenViewModel(ConfigManager configManager, IViewModelFactory factory)
        : base(factory)
    {
        _viewModelFactory = factory;
        KeepsOtherScreensVisible = false;
        AllowsInputBelowUI = false;
        AllowsInputFromLowerScreens = false;

        this.configManager = configManager;
        profiles = this.configManager.Profiles;
        Draft = Tools.DeepCopy(this.configManager.Profiles.Current);
        pluginlist = this.configManager.List;

        RefreshPluginLists();

        InitializeInputContext();
    }

    public static void OpenMenu()
    {
        if (StatsClient.CanSend && !PlayerConsent.ConsentRequested)
        {
            PlayerConsent.ShowDialog(OpenMenu);
            return;
        }

        var configManager = ConfigManager.Instance;
        var ui = Patch_SpawnPulsarServices.CoreScene.Single<PulsarUIComponent>();
        PluginsScreenViewModel menu = new(configManager, ui.ViewModelFactory);
        ui.SharedUI.CreateScreen<PluginsScreen>(menu, true);
    }

    public void RefreshPluginLists()
    {
        SelectedPlugin = null;
        SelectedModPlugin = null;

        ModPlugins.Clear();
        Plugins.Clear();

        EnabledPlugins.Clear();
        EnabledModPlugins.Clear();

        foreach (PluginData plugin in pluginlist)
        {
            if (plugin is ModPlugin modPlugin)
                ModPlugins.Add(new PluginViewModel(modPlugin, Draft, _viewModelFactory));
            else
                Plugins.Add(new PluginViewModel(plugin, Draft, _viewModelFactory));
        }

        ModPlugins.Sort(ComparePluginsByName);
        Plugins.Sort(ComparePluginsByName);

        EnabledModPlugins.AddRange([.. ModPlugins.Where(x => x.DraftEnabled)]);
        EnabledPlugins.AddRange([.. Plugins.Where(x => x.DraftEnabled)]);

        var ids = Plugins.Select(plugin => plugin.PluginData.Id);
        foreach (var missing in Draft.Plugins.ExceptBy(ids, plugin => plugin.Id))
            EnabledPlugins.Add(new PluginViewModel(missing, Draft, _viewModelFactory));
    }

    private int ComparePluginsByName(PluginViewModel x, PluginViewModel y)
    {
        return x.FriendlyName.CompareTo(y.FriendlyName, StringComparison.OrdinalIgnoreCase);
    }

    public void ReplaceDraft(Profile profile)
    {
        profile.Name = Draft.Name;
        Draft = profile;

        RefreshPluginLists();
    }

    public void ShowConsentScreen()
    {
        // Keep the checkbox reflecting the persisted consent value until the dialog completes.
        OnPropertyChanged(nameof(ConsentGiven));
        PlayerConsent.ShowDialog(() =>
        {
            OnPropertyChanged(nameof(ConsentGiven));
            RefreshPluginLists();
        });
    }

    public void Cancel() => SignalWantsClose();

    public void Apply()
    {
        SignalWantsClose();

        if (!ApplyChanges())
            return;

        var definition = ScreenTools.GetDefaultYesNoDialog();
        definition.Title = ScreenTools.GetKeyFromString("Apply Changes?");
        definition.Content = ScreenTools.GetKeyFromString(
            "A restart is required to apply changes. Would you like to restart the game now?"
        );

        _sharedUI.ShowDialog(
            new TwoOptionsDialogViewModel(definition)
            {
                ConfirmAction = () => _lifecycle.AskToRestart(),
            }
        );
    }

    public void OpenProfiles()
    {
        var viewModel = new ProfilesScreenViewModel(Draft, ReplaceDraft, _viewModelFactory);
        _sharedUI.CreateScreen<ProfilesScreen.ProfilesScreen>(viewModel, true);
    }

    public void OpenAddPlugin()
    {
        var viewModel = new AddPluginScreenViewModel(
            [.. Plugins],
            false,
            _viewModelFactory,
            () =>
            {
                RefreshPluginLists();
                OnPropertyChanged(nameof(ConsentGiven));
            }
        );
        _sharedUI.CreateScreen<AddPluginScreen.AddPluginScreen>(viewModel, true);
    }

    public void OpenAddMod()
    {
        var viewModel = new AddPluginScreenViewModel(
            [.. ModPlugins],
            true,
            _viewModelFactory,
            () =>
            {
                RefreshPluginLists();
                OnPropertyChanged(nameof(ConsentGiven));
            }
        );
        _sharedUI.CreateScreen<AddPluginScreen.AddPluginScreen>(viewModel, true);
    }

    public void OpenPluginSettings() => SelectedPlugin?.TryOpenSettingsScreen();

    public void OpenPluginDetails()
    {
        if (!CanOpenPluginDetails)
            return;

        _sharedUI.CreateScreen<PluginDetailsScreen.PluginDetailsScreen>(
            new PluginDetailsScreenViewModel(
                SelectedPlugin,
                () => OnPropertyChanged(nameof(ConsentGiven))
            ),
            true
        );
    }

    public void OpenModDetails()
    {
        if (!CanOpenModDetails)
            return;

        _sharedUI.CreateScreen<PluginDetailsScreen.PluginDetailsScreen>(
            new PluginDetailsScreenViewModel(
                SelectedModPlugin,
                () => OnPropertyChanged(nameof(ConsentGiven))
            ),
            true
        );
    }

    public void OpenSources()
    {
        void ShowSources() =>
            _sharedUI.CreateScreen<SourcesScreen.SourcesScreen>(
                new SourcesScreenViewModel(Sources, _viewModelFactory, RefreshPluginLists),
                true
            );

        if (Sources.ShowWarning)
            _sharedUI.CreateScreen<SourceWarningScreen>(
                new SourceWarningScreenViewModel(Sources, ShowSources),
                true
            );
        else
            ShowSources();
    }

    public bool ApplyChanges() => profiles.Apply(Draft, pluginlist);
}
