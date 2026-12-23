using System.Linq;
using Avalonia.Controls;
using HarmonyLib;
using Keen.Game2.Client.UI.Menu;
using Pulsar.Modern.Screens;
using Pulsar.Modern.Screens.PluginsScreen;
using Pulsar.Shared;
using Pulsar.Shared.Arguments;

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

        Button pluginsButton = __instance.CreateButton(
            ScreenTools.GetKeyFromString("Plugins"),
            PluginsScreenViewModel.OpenMenu
        );
        if (Flags.Current.Profile is not null)
        {
            string message = "Plugins are externally managed by the launch profile";
            pluginsButton.IsEnabled = false;
            ToolTip.SetTip(pluginsButton, message);
        }

        var buttons = __instance._buttonsPanel.Children;
        buttons.Insert(buttons.Count - 2, pluginsButton);

        if (buttons.FirstOrDefault(x => x.Name == "MenuQuit") is Button button)
            button.Content = HostName.GetExitText(button.Content as string, "Exit to Windows");

        var dialogs = ScreenTools.GetSharedUIComponent().DialogsConfiguration;
        string gameTitle = ScreenTools.GetKeyFromString("ExitToWindowsDialogTitle").EvaluateText();
        var title = ScreenTools.GetKeyFromString(
            HostName.GetExitText(gameTitle, "Exit To Windows")
        );
        dialogs.ConfirmExitDialog.Title = title;
        dialogs.SaveBeforeExitDialog.Title = title;
    }
}
