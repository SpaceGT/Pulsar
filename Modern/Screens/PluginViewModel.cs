using Keen.Game2.Client.UI.Library.Dialogs.OneOptionDialog;
using Keen.VRage.UI.Screens;
using Pulsar.Modern.Loader;
using Pulsar.Modern.Screens.PluginDetailsScreen;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;
using Pulsar.Shared.Stats;
using Pulsar.Shared.Stats.Model;

namespace Pulsar.Modern.Screens;

internal class PluginViewModel : AttachedViewModel
{
    public PluginData PluginData { get; private set; }

    public string SourceString => PluginData.Source;
    public string VersionString => PluginData?.Version?.ToString() ?? "N/A";
    public string StatusString => PluginData?.StatusString ?? "Missing";
    public string FriendlyName => PluginData?.FriendlyName ?? Id;
    public string Author => missingMod is null ? PluginData?.Author : "Missing";
    public string DetailDescription
    {
        get
        {
            if (!string.IsNullOrEmpty(PluginData.Description))
            {
                return PluginData.Description;
            }

            if (!string.IsNullOrEmpty(PluginData.Tooltip))
                return PluginData.Tooltip;

            return "No description";
        }
    }
    public string ShortDescription
    {
        get
        {
            if (!string.IsNullOrEmpty(PluginData.Tooltip))
                return PluginData.Tooltip;

            if (!string.IsNullOrEmpty(PluginData.Description))
                return PluginData.Description;

            return "No description";
        }
    }
    public string ToolTip
    {
        get
        {
            var tip = FriendlyName;

            if (!string.IsNullOrWhiteSpace(PluginData?.Tooltip))
                tip += "\n" + PluginData.Tooltip;

            return tip;
        }
    }
    public int Players => PluginStat.Players;
    public int Upvotes => PluginStat.Upvotes;
    public int Downvotes => PluginStat.Downvotes;
    public string VoteStatusString
    {
        get
        {
            if (Vote == 0)
                return "You have not voted.";

            if (Vote > 0)
                return "You have upvoted this.";

            return "You have downvoted this.";
        }
    }
    public bool CanVote => StatsClient.CanSend && (PluginData.Enabled || PluginStat.Tried);
    public bool ShowStatElements => StatsClient.Enabled && !PluginData.IsLocal;

    // Setter is used from Avalonia axaml, so those references don't show up.
    public bool DraftEnabled
    {
        get => draft.Contains(Id);
        set
        {
            if (PluginData is null)
            {
                if (value == DraftEnabled)
                    return;

                if (!value)
                    draft.Remove(Id);
                else if (missingMod is not null)
                    draft.Mods.Add(missingMod);
                else
                    draft.Plugins.Add(missing);

                OnPropertyChanged(nameof(DraftEnabled));
                return;
            }

            PluginData.UpdateProfile(draft, value);

            OnPropertyChanged(nameof(DraftEnabled));
            OnPropertyChanged(nameof(FriendlyName));
            OnPropertyChanged(nameof(ToolTip));
            OnPropertyChanged(nameof(Author));
            OnPropertyChanged(nameof(DetailDescription));
            OnPropertyChanged(nameof(ShortDescription));
            OnPropertyChanged(nameof(PluginConfig));
            OnPropertyChanged(nameof(DebugBuild));
        }
    }

    public bool HasSettingsMenu
    {
        get
        {
            if (pluginInstance == null)
                return false;

            return pluginInstance.HasConfigDialog;
        }
    }

    public Profile.Plugin PluginConfig => draft.GetPlugin(PluginData.Id);

    public bool DebugBuild
    {
        get => PluginConfig?.DebugBuild ?? false;
        set => PluginConfig?.DebugBuild = value;
    }

    public bool IsHidden => PluginData.Hidden;
    public bool IsSupportedEnvironment => PluginData.IsSupportedEnvironment();

    private PluginStat PluginStat { get; set; }

    private string Id => PluginData?.Id ?? missing?.Id ?? missingMod.Id.ToString();
    private int Vote => PluginStat.Vote;

    private readonly Profile draft;
    private readonly Profile.Plugin missing;
    private readonly Profile.Mod missingMod;
    private readonly PluginInstance pluginInstance;

    public PluginViewModel(Profile.Plugin missing, Profile draft)
    {
        this.missing = missing;
        this.draft = draft;
    }

    public PluginViewModel(Profile.Mod missing, Profile draft)
    {
        missingMod = missing;
        this.draft = draft;
    }

    public PluginViewModel(PluginData pluginData, Profile draft)
    {
        PluginData = pluginData;
        this.draft = draft;

        PluginStats stats = ConfigManager.Instance.Stats ?? new PluginStats();
        PluginStat = stats.GetStatsForPlugin(PluginData);

        if (PluginLoader.Instance.TryGetPluginInstance(PluginData.Id, out PluginInstance instance))
            pluginInstance = instance;
    }

    public void TryOpenSettingsScreen()
    {
        pluginInstance.OpenConfig();
    }

    public void TryVote(int vote)
    {
        if (PlayerConsent.ConsentGiven)
            StoreVote(vote);
        else
            PlayerConsent.ShowDialog(() => StoreVote(vote));
    }

    private void StoreVote(int vote)
    {
        if (!PlayerConsent.ConsentGiven)
            return;

        if (Vote == vote)
            vote = 0;

        PluginStat updatedStat = StatsClient.Vote(PluginData.Id, vote);
        if (updatedStat is null)
        {
            const string message = "Could not contact statistics server.\nPlease try again later!";

            var definition = ScreenTools.GetDefaultOkDialog();
            definition.Title = ScreenTools.GetKeyFromString("Vote Failed");
            definition.Content = ScreenTools.GetKeyFromString(message);
            definition.ConfirmOption = ScreenTools.GetKeyFromString("Ok");
            ScreenTools.GetSharedUIComponent().ShowDialog(new OneOptionDialogViewModel(definition));
            return;
        }

        PluginStats allStats = ConfigManager.Instance.Stats;
        if (allStats is not null)
            allStats.Stats[PluginData.Id] = updatedStat;

        PluginStat = allStats.Stats[PluginData.Id];
        OnPropertyChanged(nameof(Upvotes));
        OnPropertyChanged(nameof(Downvotes));
        OnPropertyChanged(nameof(VoteStatusString));
    }

    public long Rank(string query)
    {
        return PluginData.Rank(query);
    }
}
