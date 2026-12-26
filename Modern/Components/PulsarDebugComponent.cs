using Avalonia;
using Avalonia.Input;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.Client.EngineComponents;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Library.Threading;
using Keen.VRage.Render.EngineComponents;
using Keen.VRage.UI.AvaloniaInterface;
using Keen.VRage.UI.EngineComponents;
using Pulsar.Shared.Arguments;

namespace Pulsar.Modern.Components;

/// <summary>
/// Enables the game's debug menu, render debug commands, and Avalonia DevTools (Shift+F12)
/// when <see cref="Flags.DebugMenu"/> is active.
/// </summary>
internal sealed class PulsarDebugComponent : CoreSceneComponent
{
    [Service]
    private DebugMenuEngineComponent _debugMenuEngine;

    [Service]
    private RenderEngineComponent _renderEngine;

    [Service]
    private UIEngineComponent _uiEngine;

    [Init]
    private void Init()
    {
        if (!Flags.Current.DebugMenu)
            return;

        _debugMenuEngine._debugMenu.IsEnabled = true;
        _renderEngine.RenderContracts.GetRenderSystem().AreDebugCommandsEnabled = true;

        if (!TryAttachDevTools())
            AttachDevToolsWhenReadyAsync().SkipWait();
    }

    private async Task AttachDevToolsWhenReadyAsync()
    {
        await _uiEngine.WaitForUI();
        TryAttachDevTools();
    }

    private static bool TryAttachDevTools()
    {
        var mainWindow = AvaloniaApp.Instance?.MainWindow;
        if (mainWindow is null)
            return false;

        mainWindow.AttachDevTools(new KeyGesture(Key.F12, KeyModifiers.Shift));
        return true;
    }
}
