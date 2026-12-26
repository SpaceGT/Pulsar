using System.Linq;
using Keen.Game2.Client.UI.Library;
using Keen.Game2.Client.UI.Library.Dialogs;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Library.Utils;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Shared.ViewModels;
using Pulsar.Modern.Screens.PluginsScreen;
using Pulsar.Shared.Config;
using Pulsar.Shared.Stats;

namespace Pulsar.Modern.Components;

/// <summary>
/// Pulsar's UI entry point. Resolves the game's <see cref="SharedUIComponent"/> through DCS
/// service injection instead of looking it up through <c>Singleton&lt;VRageCore&gt;</c>.
/// </summary>
internal sealed class PulsarUIComponent : CoreSceneComponent
{
    [Service]
    private SharedUIComponent _sharedUI;

    [Service]
    private IViewModelFactory _viewModelFactory;

    [Service]
    private PlayerConsentComponent _playerConsent;

    public SharedUIComponent SharedUI => _sharedUI;
    public IViewModelFactory ViewModelFactory => _viewModelFactory;

    // Non-asserting equivalent of SharedUIComponent.TryGetActiveScreenOfType<T>().
    // The game's API logs an Assert.False stack trace when no screen of type T is
    // active, which is the common case when this is polled from input handlers.
    public T FindActiveScreen<T>()
        where T : ScreenView
    {
        bool hasAnySuchScreen = _sharedUI._activeScreenHandles.Any(h => h.ScreenView is T);
        return hasAnySuchScreen ? _sharedUI.TryGetActiveScreenOfType<T>() : null;
    }

    public void OpenMenu()
    {
        if (StatsClient.CanSend && !_playerConsent.ConsentRequested)
        {
            _playerConsent.ShowDialog(OpenMenu);
            return;
        }

        PluginsScreenViewModel menu = new(ConfigManager.Instance, _viewModelFactory);
        _sharedUI.CreateScreen<PluginsScreen>(menu, true);
    }
}
