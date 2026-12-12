using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Keen.Game2;
using Keen.Game2.Client.UI.InGame;
using Keen.Game2.Client.UI.Library.Dialogs.ThreeOptionsDialog;
using Keen.Game2.Game.SessionComponents;
using Keen.VRage.Core;
using Keen.VRage.Library.Threading;
using Keen.VRage.Library.Utils;
using Pulsar.Modern.Screens;
using Pulsar.Shared;

namespace Pulsar.Modern.Loader;

internal static class LoaderTools
{
    private const string ContinueArg = "-continue";
    private const string DebugArg = "-debug";

    [SuppressMessage("Interoperability", "CA1416", Justification = "Handled by SE Linux port")]
    public static void AskToRestart()
    {
        bool isInGame =
            Singleton<VRageCore>.Instance.Engine.Get<GameAppComponent>().MainMenuBootstrap is null;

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
    private static void AskSave(Action afterMenu)
    {
        var definition = ScreenTools.GetDefaultYesNoCancelDialog();
        definition.Title = ScreenTools.GetKeyFromString("Please Confirm");
        definition.Content = ScreenTools.GetKeyFromString("Save changes before restarting game?");
        definition.CancelOption = ScreenTools.GetKeyFromString("Don't Restart");

        ScreenTools
            .GetSharedUIComponent()
            .ShowDialog(
                new ThreeOptionsDialogViewModel(definition)
                {
                    ConfirmAction = () =>
                    {
                        var inGameUi = Singleton<VRageCore>
                            .Instance.Engine.Get<GameAppComponent>()
                            .GameBootstrap.GameClient.CoreEntity.TryGet<WorldSessionComponent>()
                            .OwnedSession.SessionComponents.Get<SessionInGameUISessionComponent>();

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

    public static void Restart(bool autoRejoin = false, bool? debugger = null)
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
