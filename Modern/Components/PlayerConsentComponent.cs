using System;
using Keen.Game2.Client.UI.Library;
using Keen.Game2.Client.UI.Library.Dialogs.OneOptionDialog;
using Keen.Game2.Client.UI.Library.Dialogs.ThreeOptionsDialog;
using Keen.Game2.Client.UI.Library.Dialogs.TwoOptionsDialog;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Pulsar.Modern.Screens;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Pulsar.Shared.Stats;
using SharedLoader = Pulsar.Shared.Loader;

namespace Pulsar.Modern.Components;

internal sealed class PlayerConsentComponent : CoreSceneComponent
{
    [Service]
    private SharedUIComponent _sharedUI;

    public void ShowDialog(Action continuation = null)
    {
        if (!StatsClient.CanSend)
        {
            continuation?.Invoke();
            return;
        }

        var definition = ScreenTools.GetDefaultYesNoCancelDialog();
        definition.Title = ScreenTools.GetKeyFromString("Consent");
        definition.Content = ScreenTools.GetKeyFromString(
            "Would you like to rate plugins and inform developers?\r\n"
                + "\r\n"
                + "\r\n"
                + "YES: Pulsar will send the list of enabled plugins to our server\r\n"
                + "each time the game starts. Your Steam ID is sent only in hashed form,\r\n"
                + "which makes it hard to identify you. Plugin usage statistics is kept\r\n"
                + "for up to 90 days. Votes on plugins are preserved indefinitely.\r\n"
                + "Server log files and database backups may be kept up to 90 days.\r\n"
                + "Location of data storage: European Union\r\n"
                + "\r\n"
                + "\r\n"
                + "NO:   None of your data will be sent to nor stored\r\n"
                + "on our statistics server.\r\n"
                + "Pulsar will still connect to download the statistics shown.\r\n"
        );

        _sharedUI
            .ShowDialog(
                new ThreeOptionsDialogViewModel(definition)
                {
                    ConfirmAction = () =>
                    {
                        StoreConsent(true, continuation);
                    },
                    DefaultAction = () =>
                    {
                        if (ConsentRequested && ConsentGiven)
                            ShowWithdrawConsentDialog(continuation);
                        else
                            StoreConsent(false, continuation);
                    },
                }
            );
    }

    public bool ConsentRequested =>
        !string.IsNullOrEmpty(ConfigManager.Instance.Core.DataHandlingConsentDate);

    public bool ConsentGiven => ConfigManager.Instance.Core.DataHandlingConsent;

    private void ShowWithdrawConsentDialog(Action continuation = null)
    {
        var definition = ScreenTools.GetDefaultYesNoDialog();
        definition.Title = ScreenTools.GetKeyFromString("Confirm consent withdrawal");
        definition.Content = ScreenTools.GetKeyFromString(
            "Are you sure to withdraw your consent to data handling?\r\n\r\n"
                + "Doing so would irrecoverably remove all your votes\r\n"
                + "and usage data from our statistics server."
        );

        _sharedUI
            .ShowDialog(
                new TwoOptionsDialogViewModel(definition)
                {
                    ConfirmAction = () =>
                    {
                        StoreConsent(false, continuation);
                    },
                }
            );
    }

    private void StoreConsent(bool consent, Action continuation)
    {
        if (ConsentRequested && consent == ConsentGiven)
        {
            continuation?.Invoke();
            return;
        }

        if (!StatsClient.Consent(consent))
        {
            LogFile.Error("Failed to register player consent on statistics server");

            const string message = "Could not contact statistics server.\nPlease try again later!";

            var definition = ScreenTools.GetDefaultOkDialog();
            definition.Title = ScreenTools.GetKeyFromString("Consent Failed");
            definition.Content = ScreenTools.GetKeyFromString(message);
            definition.ConfirmOption = ScreenTools.GetKeyFromString("Ok");
            _sharedUI.ShowDialog(new OneOptionDialogViewModel(definition));

            // Prevent failed initial consent prompt locking out the plugin menu
            if (!ConsentRequested && StatsClient.Enabled)
                StatsClient.Mode = StatsMode.Anonymous;

            continuation?.Invoke();
            return;
        }

        var config = ConfigManager.Instance.Core;
        config.DataHandlingConsentDate = DateTime.UtcNow.ToString("yyyy-MM-dd");
        config.DataHandlingConsent = consent;
        config.Save();

        if (consent)
            StatsClient.Track(SharedLoader.Instance.GetTrackablePluginIds());

        ConfigManager.Instance.UpdatePlayerStats();
        continuation?.Invoke();
    }
}
