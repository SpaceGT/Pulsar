using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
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

        manager.List.RequestModDetails();
        LogEnabledPlugins();

        StatsClient.BaseUrl = statsServer;
        StatsClient.Mode = (Flags.Current.NoStats, Steam.IsInitialized) switch
        {
            (true, _) => StatsMode.Disabled,
            (_, true) => StatsMode.Full,
            _ => StatsMode.Anonymous,
        };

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

    internal bool CanLoad(ModPlugin mod) =>
        CheckDependencies(mod, out var order) is null && order.All(x => IsLoaded(x.Plugin));

    private bool IsLoaded(PluginData plugin) => Plugins.Any(x => x.Key == plugin);

    private bool TryLoadPlugin(PluginData data)
    {
        if (attempted.Contains(data))
            return IsLoaded(data);

        if (CheckDependencies(data, out var order) is string error)
            return Fail(data, error);

        foreach (var (plugin, dependencies) in order)
        {
            if (LoadAssembly(plugin, dependencies))
                continue;

            if (plugin == data)
                return false;

            return Fail(data, $"Failed to load dependency {plugin}");
        }

        return true;
    }

    private string CheckDependencies(
        PluginData data,
        out List<(PluginData Plugin, List<PluginData> Dependencies)> order
    )
    {
        order = ConfigManager.Instance.List.Dependencies.Resolve(data, out string error);
        if (error is not null)
            return error;

        foreach (var (plugin, _) in order)
        {
            if (plugin == data)
                continue;

            if (corePluginIds.Contains(plugin.Id) && !IsLoaded(plugin))
                return $"Dependency on later core plugin {plugin}";

            if (Flags.Current.CheckAllPlugins)
                continue;

            foreach (PluginData other in plugin.Group)
                if (other.Enabled || IsLoaded(other))
                    return $"{plugin} and {other} cannot be enabled together.";
        }

        return null;
    }

    private bool LoadAssembly(PluginData data, List<PluginData> dependencies)
    {
        if (!attempted.Add(data))
            return IsLoaded(data);

        foreach (PluginData dependency in dependencies)
        foreach (PluginData reference in dependency.References.Values.Append(dependency))
        {
            string name = reference.LoadedAssembly.GetName().Name;
            if (data.References.TryGetValue(name, out PluginData other) && other != reference)
                return Fail(data, $"Both {other} and {reference} provide {name}");

            data.References[name] = reference;
        }

        if (!data.TryLoadAssembly(out Assembly plugin))
            return false;

        Plugins.Add(new(data, plugin));
        return true;
    }

    private static bool Fail(PluginData data, string message)
    {
        LogFile.Error($"Failed to load {data}: {message}");
        data.Status = PluginStatus.Error;
        return false;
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
        var plugins = ConfigManager.Instance.List[profiles.Current];
        var ids = plugins.Where(plugin => !plugin.IsLocal).Select(plugin => plugin.Id);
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
