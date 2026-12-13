using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using HarmonyLib;
using Keen.Game2;
using Keen.Game2.Client.UI.InGame;
using Keen.Game2.Client.UI.Library;
using Keen.VRage.Core;
using Keen.VRage.Library.Utils;
using Keen.VRage.UI.Screens;

namespace Pulsar.Modern.Launcher;

// Bridges the SE2 4.1 and 4.2 APIs so one Pulsar build runs on both, whichever it was compiled against.
// Everything that differs between the two is looked up by name here instead of referenced directly.
internal static class GameCompat
{
    // 4.1 calls the app class GameApp, 4.2 renamed it to Game2.
    public static readonly Type AppType =
        AccessTools.TypeByName("Keen.Game2.Game2") ?? AccessTools.TypeByName("Keen.Game2.GameApp");

    public static bool Is42 => AppType?.Name == "Game2";

    // Set by Patch_CaptureComponents. 4.2 moved these off the engine into the core scene,
    // so capturing them as they are built works on both versions.
    internal static GameAppComponent App;
    internal static SharedUIComponent SharedUI;
    internal static SessionInGameUISessionComponent InGameUI;

    public static GameAppComponent GetGameApp() =>
        App ?? Singleton<VRageCore>.Instance.Engine.Get<GameAppComponent>();

    public static SharedUIComponent GetSharedUI() =>
        SharedUI ?? (SharedUIComponent)AccessTools.Field(typeof(GameAppComponent), "_sharedUI")?.GetValue(GetGameApp());

    // 4.1: GameAppComponent.MainMenu, 4.2: GameAppComponent.MainMenuBootstrap.
    public static bool IsInMainMenu()
    {
        PropertyInfo prop = AccessTools.Property(typeof(GameAppComponent), "MainMenuBootstrap")
            ?? AccessTools.Property(typeof(GameAppComponent), "MainMenu");
        return prop.GetValue(GetGameApp()) != null;
    }

    private static readonly MethodInfo createScreen = typeof(SharedUIComponent)
        .GetMethods()
        .First(m => m.Name == "CreateScreen" && m.GetParameters().FirstOrDefault()?.ParameterType == typeof(ScreenViewModel));

    // 4.1: CreateScreen<TScreen>(viewModel, ...), 4.2: CreateScreen(viewModel, ...) resolved through [ViewFor].
    public static object CreateScreen(SharedUIComponent ui, ScreenViewModel viewModel, bool showCursor, ScreenLayer layer)
    {
        MethodInfo method = createScreen;
        if (method.IsGenericMethodDefinition)
            method = method.MakeGenericMethod(ScreenTypeFor(viewModel.GetType()));
        else
            RegisterViews();

        object[] args = method.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray();
        args[0] = viewModel;
        args[1] = showCursor;
        args[2] = layer;
        try
        {
            return method.Invoke(ui, args);
        }
        catch (TargetInvocationException e) when (e.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw;
        }
    }

    // Pulsar's screens follow XScreen / XScreenViewModel naming.
    private static Type ScreenTypeFor(Type viewModel) =>
        viewModel.Assembly.GetType(viewModel.FullName![..^"ViewModel".Length])
        ?? throw new InvalidOperationException($"No screen for view model {viewModel.FullName}");

    private static bool viewsRegistered;

    // 4.2's ViewForIndexer only indexes the game's own assemblies, so Pulsar adds its screens by hand.
    private static void RegisterViews()
    {
        if (viewsRegistered)
            return;

        Type indexer = AccessTools.TypeByName("Keen.VRage.UI.Views.ViewForIndexer");
        object instance = AccessTools.Property(indexer, "Instance").GetValue(null);
        var map = (IDictionary)AccessTools.Field(indexer, "_viewModelToView").GetValue(instance);
        foreach (Type screen in typeof(GameCompat).Assembly.GetTypes())
        {
            if (screen.IsAbstract || !typeof(ScreenView).IsAssignableFrom(screen))
                continue;
            Type viewModel = screen.Assembly.GetType(screen.FullName + "ViewModel");
            if (viewModel is not null)
                map[viewModel] = screen;
        }
        viewsRegistered = true;
    }

    public static IEnumerable<MethodBase> AppMethod(string name) => [AccessTools.Method(AppType, name)];
}
