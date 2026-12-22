using System.Linq;
using Keen.Game2.Client.UI.Library;
using Keen.Game2.Client.UI.Library.Dialogs;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.Library.Utils;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.UI.Screens;

namespace Pulsar.Modern.Components;

/// <summary>
/// Pulsar's UI entry point. Resolves the game's <see cref="SharedUIComponent"/> through DCS
/// service injection instead of looking it up through <c>Singleton&lt;VRageCore&gt;</c>.
/// </summary>
internal sealed class PulsarUIComponent : CoreSceneComponent
{
    [Service]
    private SharedUIComponent _sharedUI;

    // Temporary handle for the static facades (ScreenTools) until Phase 5 removes them.
    internal static PulsarUIComponent Instance { get; private set; }

    public SharedUIComponent SharedUI => _sharedUI;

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

    public IObservableDisposable OpenScreen(ScreenViewModel viewModel, bool showCursor = true) =>
        _sharedUI.CreateScreen(viewModel, showCursor);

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
