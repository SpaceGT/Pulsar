using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Keen.Game2.Client.UI.Library;
using Keen.Game2.Client.UI.Library.Dialogs.OneOptionDialog;
using Keen.Game2.Client.UI.Library.Dialogs.ThreeOptionsDialog;
using Keen.Game2.Client.UI.Library.Dialogs.TwoOptionsDialog;
using Keen.VRage.Library.Localization;
using Keen.VRage.Library.Utils;
using Keen.VRage.UI.AvaloniaInterface.Effects;
using Keen.VRage.UI.Screens;
using Pulsar.Modern.Components;

namespace Pulsar.Modern.Screens;

internal static class ScreenTools
{
    public static LocKey GetKeyFromString(string text)
    {
        return new LocKey() { TextId = StringId.Get(text) };
    }

    public static ThreeOptionsDialogDefinition GetDefaultYesNoCancelDialog()
    {
        return new ThreeOptionsDialogDefinition()
        {
            SelectedOption = ThreeOptionsDialogSelectedOption.Confirm,
            ConfirmOption = GetKeyFromString("Yes"),
            DefaultOption = GetKeyFromString("No"),
            CancelOption = GetKeyFromString("Cancel"),
            Title = GetKeyFromString("Please Confirm"),
        };
    }

    public static TwoOptionsDialogDefinition GetDefaultYesNoDialog()
    {
        return new TwoOptionsDialogDefinition()
        {
            SelectedOption = TwoOptionsDialogSelectedOption.Confirm,
            ConfirmOption = GetKeyFromString("Yes"),
            CancelOption = GetKeyFromString("No"),
            Title = GetKeyFromString("Please Confirm"),
        };
    }

    public static OneOptionDialogDefinition GetDefaultOkDialog()
    {
        return new OneOptionDialogDefinition() { ConfirmOption = GetKeyFromString("Yes") };
    }

    [SuppressMessage("Interoperability", "CA1416", Justification = "Handled by SE Linux port")]
    public static SharedUIComponent GetSharedUIComponent()
    {
        return PulsarUIComponent.Instance.SharedUI;
    }

    // Non-asserting equivalent of SharedUIComponent.TryGetActiveScreenOfType<T>().
    // The game's API logs an Assert.False stack trace when no screen of type T is
    // active, which is the common case when this is polled from input handlers.
    public static T FindActiveScreenOfType<T>()
        where T : ScreenView
    {
        return PulsarUIComponent.Instance.FindActiveScreen<T>();
    }

    public static void PlayClickSound(Control sender)
    {
        Effects.SetSound(sender, "event:/UI/HudClick");
        Effects.SetSound(sender, "");
    }
}
