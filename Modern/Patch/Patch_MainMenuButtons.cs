using System.Linq;
using Avalonia.Controls;
using HarmonyLib;
using Keen.Game2.Client.UI.Menu;
using Pulsar.Modern.Components;
using Pulsar.Modern.Screens;
using Pulsar.Shared.Arguments;
using Tools = Pulsar.Shared.Tools;

namespace Pulsar.Modern.Patch;

[HarmonyPatchCategory("Late")]
[HarmonyPatch(typeof(GameMenu), "UpdateButtons")]
internal class Patch_MainMenuButtons
{
    public static void Postfix(GameMenu __instance)
    {
        if (__instance._buttonsPanel == null)
        {
            return;
        }

        var ui = Patch_SpawnPulsarServices.CoreScene.Single<PulsarUIComponent>();
        Button pluginsButton = __instance.CreateButton(
            ScreenTools.GetKeyFromString("Plugins"),
            ui.OpenMenu
        );
        if (Flags.Current.Profile is not null)
        {
            string message = "Plugins are externally managed by the launch profile";
            pluginsButton.IsEnabled = false;
            ToolTip.SetTip(pluginsButton, message);
        }

        var buttons = __instance._buttonsPanel.Children;
        buttons.Insert(buttons.Count - 2, pluginsButton);

        if (Tools.IsWindows() && !Tools.IsWine())
            return;

        if (buttons.FirstOrDefault(x => x.Name == "MenuQuit") is Button button)
            button.Content = button.Content.ToString().Replace("Windows", "Linux");

        var dialogs = ui.SharedUI.DialogsConfiguration;
        string text = ScreenTools.GetKeyFromString("ExitToWindowsDialogTitle").EvaluateText();
        var title = ScreenTools.GetKeyFromString(text.Replace("Windows", "Linux"));
        dialogs.ConfirmExitDialog.Title = title;
        dialogs.SaveBeforeExitDialog.Title = title;
    }
}
