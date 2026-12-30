using System;
using System.IO;
using Pulsar.Shared.Arguments;
using Pulsar.Shared.Stats;
using Pulsar.Shared.Stats.Model;

namespace Pulsar.Shared.Config;

public class ConfigManager
{
    public static ConfigManager Instance { get; private set; }

    public PluginList List { get; private set; }
    public CoreConfig Core { get; private set; }
    public SourcesConfig Sources { get; private set; }
    public ProfilesConfig Profiles { get; private set; }
    public PluginStats Stats { get; private set; }

    public string PulsarDir { get; private set; }
    public string GameDir { get; private set; }

    public bool SafeMode { get; internal set; }

    internal string DataDir => Path.GetDirectoryName(PulsarDir);
    internal Version GameVersion { get; private set; }
    internal string ModDir { get; private set; }
    internal bool HasLocal { get; set; }

    public static void EarlyInit(string pulsarDir)
    {
        Instance = new()
        {
            SafeMode = Flags.Current.SafeMode,
            PulsarDir = pulsarDir,
            Core = CoreConfig.Load(pulsarDir),
        };
    }

    public static void Init(
        string gameDir,
        string modDir,
        Version gameVersion,
        RemoteHubSource[] defaultHubs
    )
    {
        ConfigManager i = Instance;
        i.GameDir = gameDir;
        i.ModDir = modDir;
        i.GameVersion = gameVersion;
        i.Profiles = ProfilesConfig.Load(i.PulsarDir);
        i.Sources = SourcesConfig.Load(i.PulsarDir, defaultHubs);
        i.List = new PluginList(i.PulsarDir, i.Sources, i.Profiles);
    }

    public void UpdatePlayerStats()
    {
        Stats = StatsClient.DownloadStats();
    }
}
