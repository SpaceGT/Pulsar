using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using DynamicData;
using Keen.VRage.UI.Screens;
using Pulsar.Shared;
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

    public bool ConsentGiven => configManager.Core.DataHandlingConsent;

    private readonly ConfigManager configManager;
    private readonly ProfilesConfig profiles;

    private readonly PluginList pluginlist;

    private PluginsScreenViewModel(ConfigManager configManager)
    {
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
        PluginsScreenViewModel menu = new(configManager);
        ScreenTools.GetSharedUIComponent().CreateScreen<PluginsScreen>(menu, true);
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
                ModPlugins.Add(new PluginViewModel(modPlugin, Draft));
            else
                Plugins.Add(new PluginViewModel(plugin, Draft));
        }

        ModPlugins.Sort(ComparePluginsByName);
        Plugins.Sort(ComparePluginsByName);

        EnabledModPlugins.AddRange([.. ModPlugins.Where(x => x.DraftEnabled)]);
        EnabledPlugins.AddRange([.. Plugins.Where(x => x.DraftEnabled)]);

        var ids = Plugins.Select(plugin => plugin.PluginData.Id);
        foreach (var missing in Draft.Plugins.ExceptBy(ids, plugin => plugin.Id))
            EnabledPlugins.Add(new PluginViewModel(missing, Draft));

        var modIds = ModPlugins.Select(mod => mod.PluginData.Id);
        foreach (var missing in Draft.Mods.ExceptBy(modIds, mod => mod.Id.ToString()))
            EnabledModPlugins.Add(new PluginViewModel(missing, Draft));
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
