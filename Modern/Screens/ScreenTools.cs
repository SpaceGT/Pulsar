using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Avalonia.Controls;
using Keen.Game2;
using Keen.Game2.Client.UI.Library;
using Keen.Game2.Client.UI.Library.Dialogs.OneOptionDialog;
using Keen.Game2.Client.UI.Library.Dialogs.ThreeOptionsDialog;
using Keen.Game2.Client.UI.Library.Dialogs.TwoOptionsDialog;
using Keen.VRage.Core;
using Keen.VRage.Library.Localization;
using Keen.VRage.Library.Utils;
using Keen.VRage.UI.AvaloniaInterface.Effects;
using Keen.VRage.UI.Screens;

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
        RegisterViews();
        return GetGameApp()._sharedUI;
    }

    private static bool viewsRegistered;

    // 4.2 resolves screens through ViewForIndexer, which only indexes the game's own assemblies.
    private static void RegisterViews()
    {
        if (viewsRegistered)
            return;

        var map = Keen.VRage.UI.Views.ViewForIndexer.Instance._viewModelToView;
        foreach (Type screen in typeof(PluginScreenBase).Assembly.GetTypes())
        {
            if (screen.IsAbstract || !typeof(PluginScreenBase).IsAssignableFrom(screen))
                continue;

            Type viewModel = screen.Assembly.GetType(screen.FullName + "ViewModel");
            if (viewModel is not null)
                map[viewModel] = screen;
        }
        viewsRegistered = true;
    }

    // patterns null picks a folder, otherwise a file matching one of them.
    public static void PickPath(string title, string startPath, string[] patterns, Action<string> onPick) =>
        GetSharedUIComponent().CreateScreen(
            new FolderPickerScreen.FolderPickerScreenViewModel(title, startPath, patterns, onPick), true, ScreenLayer.Top);

    public static void BrowseFolder(string title, string folder) =>
        GetSharedUIComponent().CreateScreen(
            new FolderPickerScreen.FolderPickerScreenViewModel(title, folder, ["*"], null), true, ScreenLayer.Top);

    public static GameAppComponent GetGameApp() => Patch.Patch_CoreScene.Scene.Single<GameAppComponent>();

    // Non-asserting equivalent of SharedUIComponent.TryGetActiveScreenOfType<T>().
    // The game's API logs an Assert.False stack trace when no screen of type T is
    // active, which is the common case when this is polled from input handlers.
    public static T FindActiveScreenOfType<T>()
        where T : ScreenView
    {
        var sharedUiComponent = GetSharedUIComponent();
        var hasAnySuchScreen = sharedUiComponent
            ._activeScreenHandles.Select((Func<ScreenHandle, ScreenView>)(x => x.ScreenView))
            .OfType<T>()
            .Any();
        return hasAnySuchScreen ? sharedUiComponent.TryGetActiveScreenOfType<T>() : null;
    }

    public static void PlayClickSound(Control sender)
    {
        Effects.SetSound(sender, "event:/UI/HudClick");
        Effects.SetSound(sender, "");
    }
}
