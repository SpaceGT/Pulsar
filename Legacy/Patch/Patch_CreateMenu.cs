using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using Pulsar.Legacy.Screens;
using Pulsar.Shared;
using Pulsar.Shared.Arguments;
using Sandbox.Graphics.GUI;
using SpaceEngineers.Game.GUI;
using VRage.Game;
using VRage.Utils;
using VRageMath;

namespace Pulsar.Legacy.Patch;

[HarmonyPatchCategory("Late")]
[HarmonyPatch(typeof(MyGuiScreenMainMenu), "CreateMainMenu")]
internal static class Patch_CreateMainMenu
{
    private static bool usedAutoRejoin = false;

    public static void Postfix(
        MyGuiScreenMainMenu __instance,
        Vector2 leftButtonPositionOrigin,
        ref Vector2 lastButtonPosition,
        MyGuiControlButton ___m_continueButton,
        MyGuiControlButton ___m_exitGameButton
    )
    {
        MyGuiControlButton lastBtn = null;
        foreach (var control in __instance.Controls)
        {
            if (control is MyGuiControlButton btn && btn.Position == lastButtonPosition)
            {
                lastBtn = btn;
                break;
            }
        }

        Vector2 position;
        if (lastBtn is null)
        {
            position = lastButtonPosition + MyGuiConstants.MENU_BUTTONS_POSITION_DELTA;
        }
        else
        {
            position = lastBtn.Position;
            lastBtn.Position = lastButtonPosition + MyGuiConstants.MENU_BUTTONS_POSITION_DELTA;
        }

        MyGuiControlButton openBtn = new(
            position,
            MyGuiControlButtonStyleEnum.StripeLeft,
            originAlign: MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_BOTTOM,
            text: new StringBuilder("Plugins"),
            onButtonClick: _ => MainPluginMenu.Open()
        )
        {
            BorderEnabled = false,
            BorderSize = 0,
            BorderHighlightEnabled = false,
            BorderColor = Vector4.Zero,
        };
        if (Flags.Current.Profile is not null)
        {
            string message = "Plugins are externally managed by the launch profile";
            openBtn.Enabled = false;
            openBtn.SetToolTip(message);
        }
        __instance.Controls.Add(openBtn);

        if (___m_exitGameButton is { } exit && (!Tools.IsWindows() || Tools.IsWine()))
            exit.Text = Regex.Replace(exit.Text, "Windows", "Linux", RegexOptions.IgnoreCase);

        if (
            ___m_continueButton is not null
            && ___m_continueButton.Visible
            && !usedAutoRejoin
            && Flags.Current.ContinueGame
        )
        {
            ___m_continueButton.PressButton();
            usedAutoRejoin = true;
        }
    }
}

[HarmonyPatchCategory("Late")]
[HarmonyPatch(typeof(MyGuiScreenMainMenu), "CreateInGameMenu")]
internal static class Patch_CreateInGameMenu
{
    public static void Postfix(
        MyGuiScreenMainMenu __instance,
        Vector2 leftButtonPositionOrigin,
        ref Vector2 lastButtonPosition
    )
    {
        Patch_CreateMainMenu.Postfix(
            __instance,
            leftButtonPositionOrigin,
            ref lastButtonPosition,
            null,
            null
        );
    }
}
