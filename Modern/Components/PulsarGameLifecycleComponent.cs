using Keen.Game2;
using Keen.Game2.Client.UI.InGame;
using Keen.Game2.Client.UI.Library;
using Keen.Game2.Client.UI.Library.Dialogs.ThreeOptionsDialog;
using Keen.Game2.Simulation.RuntimeSystems;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Library.Threading;
using Pulsar.Modern.Loader;
using Pulsar.Modern.Screens;
using System;
using System.Diagnostics.CodeAnalysis;

namespace Pulsar.Modern.Components;

/// <summary>
/// Handles Pulsar's restart flow (including the "save changes?" prompt while in game),
/// using the injected <see cref="IGameApp"/> instead of looking up GameAppComponent
/// through <c>Singleton&lt;VRageCore&gt;</c>.
/// </summary>
internal sealed class PulsarGameLifecycleComponent : CoreSceneComponent
{
    [Service]
    private GameAppComponent _gameApp;

    [Service]
    private SharedUIComponent _sharedUI;

    // Temporary handle for the static facade (LoaderTools) until Phase 5 removes it.
    internal static PulsarGameLifecycleComponent Instance { get; private set; }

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

    [SuppressMessage("Interoperability", "CA1416", Justification = "Handled by SE Linux port")]
    public void AskToRestart()
    {
        bool isInGame = _gameApp.MainMenu is null;

        void RestartGame()
        {
            LoaderTools.Unload();
            LoaderTools.Restart(isInGame);
        }

        if (isInGame)
            AskSave(RestartGame);
        else
            RestartGame();
    }

    [SuppressMessage("Interoperability", "CA1416", Justification = "Handled by SE Linux port")]
    private void AskSave(Action afterMenu)
    {
        var definition = ScreenTools.GetDefaultYesNoCancelDialog();
        definition.Title = ScreenTools.GetKeyFromString("Please Confirm");
        definition.Content = ScreenTools.GetKeyFromString("Save changes before restarting game?");
        definition.CancelOption = ScreenTools.GetKeyFromString("Don't Restart");

        _sharedUI.ShowDialog(
            new ThreeOptionsDialogViewModel(definition)
            {
                ConfirmAction = () =>
                {
                    var inGameUi = _gameApp.ClientSession.SessionComponents
                        .Get<SessionInGameUISessionComponent>();

                    inGameUi.SaveAndExecute(afterMenu).SkipWait();
                },
                DefaultAction = () =>
                {
                    afterMenu();
                },
            }
        );
    }
}
