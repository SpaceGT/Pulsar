using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Keen.Game2.Client.UI.InGame;
using Keen.Game2.Client.UI.Library;
using Keen.Game2.Client.UI.Library.Dialogs.ThreeOptionsDialog;
using Keen.Game2.Game.SessionComponents;
using Keen.Game2.Simulation.RuntimeSystems;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Library.Threading;
using Pulsar.Modern.Screens;
using Pulsar.Shared;

namespace Pulsar.Modern.Components;

/// <summary>
/// Handles Pulsar's restart flow (including the "save changes?" prompt while in game),
/// using the injected <see cref="IGameApp"/> instead of looking up GameAppComponent
/// through <c>Singleton&lt;VRageCore&gt;</c>.
/// </summary>
internal sealed class PulsarGameLifecycleComponent : CoreSceneComponent
{
    private const string ContinueArg = "-continue";
    private const string DebugArg = "-debug";

    [Service]
    private IGameApp _gameApp;

    [Service]
    private SharedUIComponent _sharedUI;

    [SuppressMessage("Interoperability", "CA1416", Justification = "Handled by SE Linux port")]
    public void AskToRestart()
    {
        bool isInGame = _gameApp.MainMenuBootstrap?.MainMenu is null;

        void RestartGame()
        {
            Unload();
            Restart(isInGame);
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
                    var inGameUi = _gameApp
                        .GameBootstrap.GameClient.GetSession()
                        .SessionComponents.Get<SessionInGameUISessionComponent>();

                    inGameUi.SaveAndExecute(afterMenu).SkipWait();
                },
                DefaultAction = () =>
                {
                    afterMenu();
                },
            }
        );
    }

    private static void Unload()
    {
        LogFile.Dispose();
    }

    public void Restart(bool autoRejoin = false, bool? debugger = null)
    {
        Shared.Launcher.ReleaseInstanceLock();
        Launcher.Game.DiscordRpc?.Dispose();
        Start(autoRejoin, debugger ?? Debugger.IsAttached);
        Process.GetCurrentProcess().Kill();
    }

    private static void Start(bool autoRejoin, bool debugger)
    {
        string fileName = Process.GetCurrentProcess().MainModule.FileName;
        List<string> args = Shared.Tools.GetRestartArgs(fileName);

        args.Remove(ContinueArg);
        if (autoRejoin)
            args.Add(ContinueArg);

        args.Remove(DebugArg);
        if (debugger)
            args.Add(DebugArg);

        ProcessStartInfo startInfo = new(
            fileName: fileName,
            arguments: string.Join(" ", args.Select(a => $"\"{a}\""))
        );

        Process.Start(startInfo);
    }
}
