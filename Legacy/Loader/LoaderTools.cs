using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using Pulsar.Shared;
using Sandbox;
using Sandbox.Game.Multiplayer;
using Sandbox.Game.Screens.Helpers;
using Sandbox.Game.World;
using Sandbox.Graphics.GUI;
using VRage;
using VRage.Audio;
using VRage.Input;
using VRage.Plugins;
using VRage.Utils;

namespace Pulsar.Legacy.Loader;

internal static class LoaderTools
{
    private const string ContinueArg = "-continue";
    private const string DebugArg = "-debug";

    public static void AskToRestart()
    {
        bool isInGame = MySession.Static is not null;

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

    /// <summary>
    /// From WesternGamer/InGameWorldLoading
    /// </summary>
    /// <param name="afterMenu">Action after code is executed.</param>
    private static void AskSave(Action afterMenu)
    {
        // Sync.IsServer is backwards
        if (!Sync.IsServer)
        {
            afterMenu();
            return;
        }

        string message = "";
        bool isCampaign = false;
        MyMessageBoxButtonsType buttonsType = MyMessageBoxButtonsType.YES_NO_CANCEL;

        // Sync.IsServer is backwards
        if (Sync.IsServer && !MySession.Static.Settings.EnableSaving)
        {
            message +=
                "Are you sure that you want to restart the game? All progress from the last checkpoint will be lost.";
            isCampaign = true;
            buttonsType = MyMessageBoxButtonsType.YES_NO;
        }
        else
        {
            message += "Save changes before restarting game?";
        }

        MyGuiScreenMessageBox saveMenu = MyGuiSandbox.CreateMessageBox(
            buttonType: buttonsType,
            messageText: new StringBuilder(message),
            messageCaption: MyTexts.Get(MyCommonTexts.MessageBoxCaptionPleaseConfirm),
            callback: ShowSaveMenuCallback,
            cancelButtonText: MyStringId.GetOrCompute("Don't Restart")
        );
        saveMenu.InstantClose = false;
        MyGuiSandbox.AddScreen(saveMenu);

        void ShowSaveMenuCallback(MyGuiScreenMessageBox.ResultEnum callbackReturn)
        {
            if (isCampaign)
            {
                if (callbackReturn == MyGuiScreenMessageBox.ResultEnum.YES)
                    afterMenu();

                return;
            }

            switch (callbackReturn)
            {
                case MyGuiScreenMessageBox.ResultEnum.YES:
                    MyAsyncSaving.Start(
                        delegate
                        {
                            MySandboxGame.Static.OnScreenshotTaken +=
                                UnloadAndExitAfterScreenshotWasTaken;
                        }
                    );
                    break;

                case MyGuiScreenMessageBox.ResultEnum.NO:
                    MyAudio.Static.Mute = true;
                    MyAudio.Static.StopMusic();
                    afterMenu();
                    break;
                case MyGuiScreenMessageBox.ResultEnum.CANCEL:
                    break;
                default:
                    break;
            }
        }

        void UnloadAndExitAfterScreenshotWasTaken(object sender, EventArgs e)
        {
            MySandboxGame.Static.OnScreenshotTaken -= UnloadAndExitAfterScreenshotWasTaken;
            afterMenu();
        }
    }

    private static void Unload()
    {
        LogFile.Dispose();
        MySessionLoader.Unload();
        MySandboxGame.Config.ControllerDefaultOnStart = MyInput.Static.IsJoystickLastUsed;
        MySandboxGame.Config.Save();
        MyScreenManager.CloseAllScreensNowExcept(null);
        MyPlugins.Unload();
    }

    private static void Restart(bool autoRejoin = false, bool? debugger = null)
    {
        SaveTextureCache();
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

    public static void SaveTextureCache()
    {
        try
        {
            object fileTextures = AccessTools
                .Field("VRage.Render11.Common.MyManagers:FileTextures")
                ?.GetValue(null);

            if (fileTextures is null)
                return;

            object cache = AccessTools
                .DeclaredField(fileTextures.GetType(), "m_lowMipMapTextureCache")
                .GetValue(fileTextures);

            if (cache is null)
                return;

            AccessTools
                .DeclaredMethod(cache.GetType(), "Save", [typeof(bool)])
                .Invoke(cache, [false]);
        }
        catch (Exception e)
        {
            LogFile.Warn($"Failed to save the low mip texture cache: {e}");
        }
    }
}
