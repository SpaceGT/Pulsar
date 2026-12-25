using System.Linq;
using Keen.Game2.Client.UI.Library;
using Keen.Game2.Client.UI.Library.Dialogs;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Library.Utils;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Shared.ViewModels;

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

    // Temporary handle for the static facades (ScreenTools) until Phase 5 removes them.
    internal static PulsarUIComponent Instance { get; private set; }

    public SharedUIComponent SharedUI => _sharedUI;
    public IViewModelFactory ViewModelFactory => _viewModelFactory;

    [Init]
    private void Init()
    {
        Instance = this;
    }

    [Destructor]
    private void Destroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void OpenScreen<TScreen>(ScreenViewModel viewModel, bool pauseGame = true) 
        where TScreen : ScreenView, new() => 
        _sharedUI.CreateScreen<TScreen>(viewModel, pauseGame);

    public IObservableDisposable ShowDialog(DialogViewModel dialog) => _sharedUI.ShowDialog(dialog);

    // Non-asserting equivalent of SharedUIComponent.TryGetActiveScreenOfType<T>().
    // The game's API logs an Assert.False stack trace when no screen of type T is
    // active, which is the common case when this is polled from input handlers.
    public T FindActiveScreen<T>()
        where T : ScreenView
    {
        bool hasAnySuchScreen = _sharedUI._activeScreenHandles.Any(h => h.ScreenView is T);
        return hasAnySuchScreen ? _sharedUI.TryGetActiveScreenOfType<T>() : null;
    }
}
