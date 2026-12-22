using Keen.Game2.Client.UI.HUD.Toolbar;
using Keen.Game2.Client.UI.Library;
using Keen.Game2.Client.UI.Library.Dialogs.TwoOptionsDialog;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.Core.Input;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.Input;
using Keen.VRage.Input.EngineComponents;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.UI.Shared.ViewModels;
using Pulsar.Modern.Screens;
using Pulsar.Modern.Screens.PluginConfigurationScreen;
using Pulsar.Modern.Screens.PluginsScreen;
using Pulsar.Shared;
using Pulsar.Shared.Config;

namespace Pulsar.Modern.Components;

/// <summary>
/// Handles Pulsar's global keyboard shortcuts (Ctrl+Alt+F5, Ctrl+Alt+/, Ctrl+Alt+L) via
/// DCS-injected <see cref="InputEngineComponent"/>, <see cref="PulsarUIComponent"/>, and
/// <see cref="PulsarGameLifecycleComponent"/>.
/// </summary>
internal sealed class PulsarShortcutsComponent : CoreSceneComponent
{
    [Service]
    private InputEngineComponent _input;

    [Service]
    private PulsarUIComponent _ui;

    [Service]
    private SharedUIComponent _sharedUI;

    [Service]
    private IViewModelFactory _viewModelFactory;

    [Service]
    private PulsarGameLifecycleComponent _lifecycle;

    internal static PulsarShortcutsComponent Instance { get; private set; }

    internal bool ReloadKeyPressed { get; set; }

    [Init]
    private void Init()
    {
        Instance = this;
        _input.DeviceManager.OnBeforeProcessInput += HandlePulsarInput;
    }

    [Destructor]
    private void Destroy()
    {
        _input.DeviceManager.OnBeforeProcessInput -= HandlePulsarInput;
        if (Instance == this)
            Instance = null;
    }

    private void HandlePulsarInput(InputDeviceManager deviceManager)
    {
        IInputDevice keyboard = deviceManager.Keyboard;

        if (keyboard == null)
            return;

        if (!keyboard.HasChanged)
            return;

        if (
            !keyboard.GetDigitalState(KeyboardInputs.Alt)
            || !keyboard.GetDigitalState(KeyboardInputs.Control)
        )
            return;

        ToolbarScreen screen = _ui.FindActiveScreen<ToolbarScreen>();
        PluginsScreen pluginsScreen = _ui.FindActiveScreen<PluginsScreen>();

        if (!(screen?.IsVisible ?? false) && !(pluginsScreen?.IsVisible ?? false))
            return;

        if (keyboard.GetDigitalState(KeyboardInputs.F5))
        {
            AskToRestart();
            ReloadKeyPressed = true;
        }

        if (keyboard.GetDigitalState(KeyboardInputs.OemForwardSlash) && pluginsScreen == null)
            _sharedUI.CreateScreen<PluginConfigurationScreen>(
                new PluginConfigurationScreenViewModel(
                    ConfigManager.Instance.List,
                    _viewModelFactory
                ),
                true
            );

        if (keyboard.GetDigitalState(KeyboardInputs.L))
            AskToShowLogs();
    }

    private void AskToRestart()
    {
        var definition = ScreenTools.GetDefaultYesNoDialog();
        definition.Content = ScreenTools.GetKeyFromString("Restart Space Engineers?");

        _sharedUI.ShowDialog(
            new TwoOptionsDialogViewModel(definition)
            {
                ConfirmAction = () =>
                {
                    _lifecycle.AskToRestart();
                },
            }
        );
    }

    private void AskToShowLogs()
    {
        var definition = ScreenTools.GetDefaultYesNoDialog();
        definition.Content = ScreenTools.GetKeyFromString("Show Space Engineers and Pulsar logs?");

        _sharedUI.ShowDialog(
            new TwoOptionsDialogViewModel(definition)
            {
                ConfirmAction = () =>
                {
                    LogFile.GameLog.Open();
                    LogFile.Open();
                },
            }
        );
    }
}
