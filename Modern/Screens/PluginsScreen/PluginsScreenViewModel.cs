using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using DynamicData;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Shared.ViewModels;
using Pulsar.Modern.Components;
using Pulsar.Shared;
using Pulsar.Shared.Arguments;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;
using Pulsar.Shared.Stats;

namespace Pulsar.Modern.Screens.PluginsScreen;

internal class PluginsScreenViewModel : ScreenViewModel
{
    public List<PluginViewModel> Plugins { get; private set; } = [];
    public List<PluginViewModel> ModPlugins { get; private set; } = [];

    public ObservableCollection<PluginViewModel> EnabledPlugins { get; private set; } = [];
    public ObservableCollection<PluginViewModel> EnabledModPlugins { get; private set; } = [];

    public PluginViewModel SelectedPlugin { get; set; }

    public PluginViewModel SelectedModPlugin { get; set; }

    public Profile Draft { get; private set; }

    public SourcesConfig Sources => configManager.Sources;

    public bool ShowSourcesButton => Flags.Current.CustomSources;
    public bool ShowConsentBox => StatsClient.CanSend;

    public bool ConsentGiven => configManager.Core.DataHandlingConsent;

    private readonly ConfigManager configManager;
    private readonly ProfilesConfig profiles;

    private readonly PluginList pluginlist;
    private readonly IViewModelFactory _viewModelFactory;

    internal IViewModelFactory ViewModelFactory => _viewModelFactory;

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
        var ui = PulsarUIComponent.Instance;
        PluginsScreenViewModel menu = new(configManager, ui.ViewModelFactory);
        ui.SharedUI.CreateScreen<PluginsScreen>(menu, true);
    }

    public void RefreshPluginLists()
    {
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

    public void ShowConsentScreen() =>
        PlayerConsent.ShowDialog(() =>
        {
            OnPropertyChanged(nameof(ConsentGiven));
            RefreshPluginLists();
        });

    public bool ApplyChanges() => profiles.Apply(Draft, pluginlist);
}
