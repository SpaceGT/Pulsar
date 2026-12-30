using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using DynamicData;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Library.UI;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Shared.ViewModels;
using Keen.Game2.Client.UI.Library;
using Pulsar.Modern.Screens.PluginDetailsScreen;
using Pulsar.Shared;
using Pulsar.Shared.Stats;

namespace Pulsar.Modern.Screens.AddPluginScreen;

internal partial class AddPluginScreenViewModel : ScreenViewModel
{
    public ObservableCollection<PluginViewModel> Plugins { get; private set; }
    public readonly bool Mods;
    public string Title => Mods ? "Mod List" : "Plugin List";

    public IReadOnlyList<SortingMethod> SortMethods { get; } =
    [
        .. Enum.GetValues<SortingMethod>()
            .Where(sortMethod =>
                StatsClient.Enabled
                || sortMethod is not (SortingMethod.Usage or SortingMethod.Rating)
            ),
    ];

    [Notify]
    [NotifyAlso(nameof(HasSearchText))]
    private string _searchText = string.Empty;

    public bool HasSearchText => !string.IsNullOrEmpty(SearchText);

    // Null until the user picks a sort or types a search, so the ComboBox shows its placeholder.
    [Notify]
    private SortingMethod? _selectedSortMethod;

    private string filter = string.Empty;
    private bool updatingSelection;

    private readonly List<PluginViewModel> plugins;
    [Service]
    private readonly SharedUIComponent _sharedUI;
    private event Action OnScreenClose;

    public enum SortingMethod : int
    {
        Name,
        Search,
        Usage,
        Rating,
        Random,
    }

    public AddPluginScreenViewModel(
        List<PluginViewModel> plugins,
        bool mods,
        IViewModelFactory factory,
        Action onScreenClose = null
    )
        : base(factory)
    {
        KeepsOtherScreensVisible = false;
        AllowsInputBelowUI = false;
        AllowsInputFromLowerScreens = false;
        InitializeInputContext();

        Mods = mods;

        this.plugins = plugins;
        Plugins = [];
        OnScreenClose = onScreenClose;

        PropertyChanged += OnViewModelPropertyChanged;

        SortPlugins(SortingMethod.Random);
    }

    public override void OnDispose()
    {
        base.OnDispose();
        OnScreenClose?.Invoke();
    }

    private void OnViewModelPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (updatingSelection)
            return;

        if (e.PropertyName == nameof(SearchText))
        {
            filter = SearchText ?? string.Empty;

            if (!string.IsNullOrEmpty(SearchText))
            {
                updatingSelection = true;
                SelectedSortMethod = SortingMethod.Search;
                updatingSelection = false;
            }

            SortPlugins(SortingMethod.Search);
        }
        else if (e.PropertyName == nameof(SelectedSortMethod))
        {
            if (SelectedSortMethod is not SortingMethod sortMethod)
                return;

            if (sortMethod != SortingMethod.Search)
            {
                updatingSelection = true;
                SearchText = string.Empty;
                updatingSelection = false;
                filter = string.Empty;
            }

            SortPlugins(sortMethod);
        }
    }

    public void Cancel() => SignalWantsClose();

    public void ClearSearch() => SearchText = string.Empty;

    public void OpenPluginDetails(PluginViewModel pluginVM) =>
        _sharedUI.CreateScreen<PluginDetailsScreen.PluginDetailsScreen>(new PluginDetailsScreenViewModel(pluginVM), true);

    public void SortPlugins(SortingMethod sort)
    {
        switch (sort)
        {
            case SortingMethod.Random:
                Tools.Shuffle(plugins);
                break;
            case SortingMethod.Name:
                plugins.Sort(ComparePluginsByName);
                break;
            case SortingMethod.Usage:
                plugins.Sort(ComparePluginsByUsage);
                break;
            case SortingMethod.Rating:
                plugins.Sort(ComparePluginsByRating);
                break;
            case SortingMethod.Search:
                SortPluginsBySearch();
                break;
            default:
                plugins.Sort(ComparePluginsByName);
                break;
        }

        var visible = plugins.Where(x => !x.IsHidden);
        Plugins.Clear();

        if (string.IsNullOrWhiteSpace(filter))
        {
            Plugins.AddRange(visible.Where(x => x.IsSupportedEnvironment));
            Plugins.AddRange(visible.Where(x => !x.IsSupportedEnvironment));
        }
        else
        {
            Plugins.AddRange(plugins.Where(x => x.IsHidden && x.PluginData.MatchName(filter)));
            Plugins.AddRange(visible);
        }
    }

    private void SortPluginsBySearch()
    {
        if (string.IsNullOrWhiteSpace(filter))
            return;

        var scoreCache = plugins.ToDictionary(p => p, p => p.Rank(filter));
        plugins.Sort(Comparator);

        int Comparator(PluginViewModel x, PluginViewModel y)
        {
            int comp = scoreCache[y].CompareTo(scoreCache[x]);
            return comp == 0 ? ComparePluginsByName(x, y) : comp;
        }
    }

    private int ComparePluginsByName(PluginViewModel x, PluginViewModel y)
    {
        return x.FriendlyName.CompareTo(y.FriendlyName, StringComparison.OrdinalIgnoreCase);
    }

    private int ComparePluginsByUsage(PluginViewModel x, PluginViewModel y)
    {
        int usage = -x.Players.CompareTo(y.Players);
        if (usage != 0)
            return usage;
        return ComparePluginsByName(x, y);
    }

    private int ComparePluginsByRating(PluginViewModel x, PluginViewModel y)
    {
        int ratingX = x.Upvotes - x.Downvotes;
        int ratingY = y.Upvotes - y.Downvotes;
        int rating = -ratingX.CompareTo(ratingY);
        if (rating != 0)
            return rating;
        return ComparePluginsByName(x, y);
    }
}

