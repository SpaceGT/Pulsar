using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using HarmonyLib;
using Pulsar.Protocol.Interface;
using Pulsar.Shared.Arguments;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;
using Pulsar.Shared.Splash;
using Pulsar.Shared.Stats;

namespace Pulsar.Shared;

public class Loader
{
    public static Loader Instance;
    public readonly List<KeyValuePair<PluginData, Assembly>> Plugins = [];

    private readonly CoreConfig config;
    private readonly SplashManager splash;
    private readonly ProfilesConfig profiles;
    private readonly string[] corePluginIds;

    public Loader(string statsServer, string[] forceEnable = null)
    {
        ConfigManager manager = ConfigManager.Instance;
        config = manager.Core;
        profiles = manager.Profiles;

        splash = SplashManager.Instance;

        LogEnabledPlugins();

        StatsClient.BaseUrl = statsServer;
        StatsClient.Mode = (Flags.Current.NoStats, Steam.IsInitialized) switch
        {
            (true, _) => StatsMode.Disabled,
            (_, true) => StatsMode.Full,
            _ => StatsMode.Anonymous,
        };
        AskDataConsent();

        // Check harmony version
        Version expectedHarmony = new(ConfigManager.HarmonyVersion);
        Version actualHarmony = typeof(Harmony).Assembly.GetName().Version;
        if (expectedHarmony != actualHarmony)
            LogFile.Warn(
                $"Unexpected Harmony version, plugins may be unstable. Expected {expectedHarmony} but found {actualHarmony}"
            );

        splash?.SetText("Instantiating plugins...");
        LogFile.WriteLine("Instantiating plugins");

        StringBuilder debugCompileResults = new();
        if (Flags.Current.CheckAllPlugins)
            debugCompileResults.Append("Plugins that failed to compile:").AppendLine();

        // FIXME: Treat as a plugin dependency in the future.
        forceEnable = Flags.Current.Bare ? [] : forceEnable ?? [];
        corePluginIds = forceEnable;
        foreach (string id in forceEnable)
        {
            if (
                ConfigManager.Instance.List.TryGetPlugin(id, out PluginData data)
                && data.TryLoadAssembly(out Assembly plugin)
            )
            {
                Plugins.Add(new(data, plugin));
                continue;
            }

            string name = data?.ToString() ?? id;
            string message = $"Failed to load core plugin {name}";
            LogFile.Error(message);

            string fullMessage = $"{message}\nPulsar cannot continue loading!";
            Tools.ShowMessageBox(fullMessage, PromptButtons.Ok, PromptIcon.Error, "Pulsar cannot continue");

            Environment.Exit(1);
        }

        //TODO: Compile in parallel
        foreach (PluginData data in GetEnabledPlugins())
        {
            if (VerifySafeMode())
                break;

            if (forceEnable.Contains(data.Id))
                continue;

            if (data.TryLoadAssembly(out Assembly plugin))
            {
                Plugins.Add(new(data, plugin));
                if (data.IsLocal)
                    ConfigManager.Instance.HasLocal = true;
            }
            else if (
                Flags.Current.CheckAllPlugins
                && data is not ModPlugin
                && data.IsSupportedEnvironment()
            )
            {
                debugCompileResults
                    .Append(data.FriendlyName ?? "(null)")
                    .Append(" - ")
                    .Append(data.Id ?? "(null)")
                    .Append(" by ")
                    .Append(data.Author ?? "(null)")
                    .AppendLine();
            }
        }

        if (VerifySafeMode())
            Plugins.RemoveAll(plugin => !forceEnable.Contains(plugin.Key.Id));

        if (Flags.Current.CheckAllPlugins)
            LogFile.WriteLine(debugCompileResults.ToString());

        Task.Run(() =>
        {
            ConfigManager.Instance.UpdatePlayerStats();
            ReportEnabledPlugins();
        });
    }

    private static bool VerifySafeMode()
    {
        ConfigManager manager = ConfigManager.Instance;
        if (manager.SafeMode || !Tools.Interface.TakeEscapePressed())
            return manager.SafeMode;

        manager.SafeMode = ShowSafeModePrompt() == PromptResult.Yes;

        if (manager.SafeMode)
            LogFile.Warn("Safe mode active. No user plugins will be loaded!");

        return manager.SafeMode;
    }

    internal static PromptResult ShowSafeModePrompt() =>
        Tools.ShowMessageBox(
            "Escape pressed: Start the game with user plugins disabled?",
            PromptButtons.YesNo,
            PromptIcon.Question,
            "Safe mode"
        );

    private void AskDataConsent()
    {
        if (!StatsClient.CanSend || Flags.Current.NoPrompt || !string.IsNullOrEmpty(config.DataHandlingConsentDate))
            return;

        PromptResult result = ShowConsentPrompt();

        // Closed the window without picking? Ask again next launch.
        if (result is not (PromptResult.Yes or PromptResult.No))
            return;

        bool consent = result == PromptResult.Yes;
        if (consent && !StatsClient.Consent(true))
        {
            LogFile.Error("Failed to register player consent on statistics server");
            StatsClient.Mode = StatsMode.Anonymous;
            return;
        }

        config.DataHandlingConsentDate = DateTime.UtcNow.ToString("yyyy-MM-dd");
        config.DataHandlingConsent = consent;
        config.Save();
    }

    internal static PromptResult ShowConsentPrompt() =>
        Tools.ShowMessageBox(
            "Would you like to rate plugins and inform developers?\n\n"
                + "YES: Pulsar will send the list of enabled plugins to our server each time the game starts. "
                + "Your Steam ID is sent only in hashed form, which makes it hard to identify you. "
                + "Plugin usage statistics are kept for up to 90 days. Votes on plugins are preserved indefinitely. "
                + "Server log files and database backups may be kept up to 90 days. "
                + "Location of data storage: European Union.\n\n"
                + "NO: None of your data will be sent to nor stored on our statistics server. "
                + "Pulsar will still connect to download the statistics shown.\n\n"
                + "You can change this later in the Pulsar plugin menu.",
            PromptButtons.YesNo,
            PromptIcon.Question,
            "Plugin statistics"
        );

    private void ReportEnabledPlugins()
    {
        if (!StatsClient.CanSend || !ConfigManager.Instance.Core.DataHandlingConsent)
            return;

        splash?.SetText("Reporting plugin usage...");
        LogFile.WriteLine("Reporting plugin usage");

        // Config has already been validated at this point so all enabled plugins will have list items
        // FIXME: Move into a background thread
        if (StatsClient.Track(GetTrackablePluginIds()))
            LogFile.WriteLine("List of enabled plugins has been sent to the statistics server");
        else
            LogFile.Error("Failed to send the list of enabled plugins to the statistics server");
    }

    // Enabled non-local profile plugins plus the force-enabled core plugins,
    // all of which got loaded since a failed core plugin exits Pulsar
    public string[] GetTrackablePluginIds()
    {
        return [.. profiles.Current.GetPluginIDs(false).Union(corePluginIds)];
    }

    private IEnumerable<PluginData> GetEnabledPlugins()
    {
        foreach (PluginData plugin in ConfigManager.Instance.List)
        {
            string id = plugin.Id;
            bool enabled = profiles.Current.Contains(id);

            if (enabled || (Flags.Current.CheckAllPlugins && !plugin.IsLocal && plugin.IsCompiled))
                yield return plugin;
        }
    }

    private void LogEnabledPlugins()
    {
        List<string> plugins = [];
        List<string> mods = [];

        foreach (PluginData plugin in GetEnabledPlugins())
            (plugin is ModPlugin ? mods : plugins).Add(plugin.ToString());

        LogFile.WriteLine($"Enabled Plugins: {string.Join(", ", plugins.DefaultIfEmpty("None"))}");
        LogFile.WriteLine($"Enabled Mods: {string.Join(", ", mods.DefaultIfEmpty("None"))}");
    }
}
