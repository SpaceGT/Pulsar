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
    private readonly HashSet<PluginData> attempted = [];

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
                && TryLoadPlugin(data)
            )
                continue;

            string name = data?.ToString() ?? id;
            string message = $"Failed to load core plugin {name}";
            LogFile.Error(message);

            string fullMessage = $"{message}\nPulsar cannot continue loading!";
            Tools.ShowMessageBox(fullMessage, PromptButtons.Ok, PromptIcon.Error);

            Environment.Exit(1);
        }

        //TODO: Compile in parallel
        foreach (PluginData data in GetEnabledPlugins())
        {
            if (VerifySafeMode())
                break;

            if (forceEnable.Contains(data.Id))
                continue;

            if (TryLoadPlugin(data))
            {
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

        PluginData.ShareGlobals(Plugins.Select(plugin => plugin.Key));

        if (Flags.Current.CheckAllPlugins)
            LogFile.WriteLine(debugCompileResults.ToString());

        string[] ids = GetTrackablePluginIds();
        Task.Run(() =>
        {
            ConfigManager.Instance.UpdatePlayerStats();
            ReportEnabledPlugins(ids);
        });
    }

    private bool TryLoadPlugin(PluginData data)
    {
        if (!attempted.Add(data))
            return data.LoadedAssembly is not null;

        bool Fail(string message)
        {
            LogFile.Error($"Failed to load {data}: {message}");
            data.Status = PluginStatus.Error;
            return false;
        }

        foreach (string id in data.DependencyIds ?? [])
        {
            if (string.IsNullOrWhiteSpace(id))
                continue;

            PluginData dependency = data.Dependencies.Find(x => x.Id == id);
            if (dependency is ModPlugin)
                continue;

            if (id == data.Id || dependency?.Dependencies.Contains(data) == true)
                return Fail($"Cyclic dependency on {id}");

            bool core = corePluginIds.Contains(id);
            if (dependency is null || !core && !IsEnabled(dependency))
                return Fail($"Missing or disabled dependency {id}");

            if (core && dependency.LoadedAssembly is null)
                return Fail($"Dependency on later core plugin {id}");

            if (!TryLoadPlugin(dependency))
                return Fail($"Failed to load dependency {id}");

            foreach (PluginData reference in dependency.References.Values.Append(dependency))
            {
                string name = reference.LoadedAssembly.GetName().Name;
                if (data.References.TryGetValue(name, out PluginData other) && other != reference)
                    return Fail($"Both {other} and {reference} provide {name}");

                data.References[name] = reference;
            }
        }

        if (!data.TryLoadAssembly(out Assembly plugin))
            return false;

        Plugins.Add(new(data, plugin));
        return true;
    }

    private static bool VerifySafeMode()
    {
        ConfigManager manager = ConfigManager.Instance;
        if (manager.SafeMode || !Tools.Interface.TakeEscapePressed())
            return manager.SafeMode;

        PromptResult result = Tools.ShowMessageBox(
            "Escape pressed: Start the game with user plugins disabled?",
            PromptButtons.YesNo,
            PromptIcon.Question
        );
        manager.SafeMode = result == PromptResult.Yes;

        if (manager.SafeMode)
            LogFile.Warn("Safe mode active. No user plugins will be loaded!");

        return manager.SafeMode;
    }

    private void ReportEnabledPlugins(string[] ids)
    {
        if (!StatsClient.CanSend || !ConfigManager.Instance.Core.DataHandlingConsent)
            return;

        splash?.SetText("Reporting plugin usage...");
        LogFile.WriteLine("Reporting plugin usage");

        if (StatsClient.Track(ids))
            LogFile.WriteLine("List of enabled plugins has been sent to the statistics server");
        else
            LogFile.Error("Failed to send the list of enabled plugins to the statistics server");
    }

    // Enabled non-local profile plugins plus the force-enabled core plugins,
    // all of which got loaded since a failed core plugin exits Pulsar
    public string[] GetTrackablePluginIds()
    {
        var plugins = ConfigManager.Instance.List.Where(plugin => !plugin.IsLocal);
        var ids = profiles
            .Current.GetPluginIDs(false)
            .Intersect(plugins.Select(plugin => plugin.Id));
        return [.. ids.Union(corePluginIds)];
    }

    private bool IsEnabled(PluginData plugin) =>
        profiles.Current.Contains(plugin.Id)
        || (Flags.Current.CheckAllPlugins && !plugin.IsLocal && plugin.IsCompiled);

    private IEnumerable<PluginData> GetEnabledPlugins() =>
        ConfigManager.Instance.List.Where(IsEnabled);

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
