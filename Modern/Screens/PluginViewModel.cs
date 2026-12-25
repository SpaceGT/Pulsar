using System.ComponentModel;
using Keen.Game2.Client.UI.Library.Dialogs.OneOptionDialog;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Library.UI;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Shared.ViewModels;
using Keen.Game2.Client.UI.Library;
using Pulsar.Modern.Loader;
using Pulsar.Modern.Screens.PluginDetailsScreen;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;
using Pulsar.Shared.Stats;
using Pulsar.Shared.Stats.Model;

namespace Pulsar.Modern.Screens;

internal partial class PluginViewModel : AttachedViewModel
{
    public PluginData PluginData { get; private set; }

    public string SourceString => PluginData.Source;
    public string VersionString => PluginData?.Version?.ToString() ?? "N/A";
    public string StatusString => PluginData?.StatusString ?? "Missing";
    public string FriendlyName => missing?.Id ?? PluginData.FriendlyName;
    public string Author => PluginData?.Author;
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
        get => ReadDraftEnabled();
        set
        {
            if (missing is not null && value == ReadDraftEnabled())
                return;

            _draftEnabled = value;
            OnPropertyChanged(nameof(DraftEnabled));
            if (missing is not null)
                return;

            OnPropertyChanged(nameof(FriendlyName));
            OnPropertyChanged(nameof(ToolTip));
            OnPropertyChanged(nameof(Author));
            OnPropertyChanged(nameof(DetailDescription));
            OnPropertyChanged(nameof(ShortDescription));
            OnPropertyChanged(nameof(PluginConfig));
            OnPropertyChanged(nameof(DebugBuild));
        }
    }

    private bool _draftEnabled;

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

    [Notify]
    [NotifyAlso(nameof(Players))]
    [NotifyAlso(nameof(Upvotes))]
    [NotifyAlso(nameof(Downvotes))]
    [NotifyAlso(nameof(VoteStatusString))]
    [NotifyAlso(nameof(CanVote))]
    private PluginStat _pluginStat;

    private int Vote => PluginStat.Vote;

    private readonly Profile draft;
    private readonly Profile.Plugin missing;
    private readonly PluginInstance pluginInstance;
    [Service]
    private readonly SharedUIComponent _sharedUI;

    public PluginViewModel(Profile.Plugin missing, Profile draft, IViewModelFactory factory)
        : base(factory)
    {
        this.missing = missing;
        this.draft = draft;

        _draftEnabled = ReadDraftEnabled();
        PropertyChanged += OnPluginPropertyChanged;
    }

    public PluginViewModel(PluginData pluginData, Profile draft, IViewModelFactory factory)
        : base(factory)
    {
        PluginData = pluginData;
        this.draft = draft;

        PluginStats stats = ConfigManager.Instance.Stats ?? new PluginStats();
        _pluginStat = stats.GetStatsForPlugin(PluginData);

        _draftEnabled = ReadDraftEnabled();
        PropertyChanged += OnPluginPropertyChanged;

        if (PluginLoader.Instance.TryGetPluginInstance(PluginData.Id, out PluginInstance instance))
            pluginInstance = instance;
    }

    private bool ReadDraftEnabled() =>
        draft is not null && draft.Contains(missing?.Id ?? PluginData.Id);

    private void OnPluginPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DraftEnabled))
            ApplyDraftEnabled(_draftEnabled);
    }

    private void ApplyDraftEnabled(bool value)
    {
        if (missing is not null)
        {
            if (value)
                draft.Plugins.Add(missing);
            else
                draft.Remove(missing.Id);
            return;
        }

        PluginData.UpdateProfile(draft, value);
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
            _sharedUI.ShowDialog(new OneOptionDialogViewModel(definition));
            return;
        }

        PluginStats allStats = ConfigManager.Instance.Stats;
        if (allStats is not null)
            allStats.Stats[PluginData.Id] = updatedStat;

        PluginStat = allStats.Stats[PluginData.Id];
    }

    public long Rank(string query)
    {
        return PluginData.Rank(query);
    }
}
