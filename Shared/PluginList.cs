using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;
using LibGit2Sharp;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;
using Pulsar.Shared.Network;
using Pulsar.Shared.Splash;

namespace Pulsar.Shared;

public class PluginList : IEnumerable<PluginData>
{
    private static readonly StringComparer PathComparer = Tools.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    private readonly Dictionary<string, Dictionary<string, PluginData>> remoteHubPlugins = [];
    private readonly Dictionary<string, Dictionary<string, PluginData>> localHubPlugins = new(
        PathComparer
    );
    private readonly Dictionary<string, PluginData> modPlugins = [];
    private readonly Dictionary<string, PluginData> remotePrebuiltPlugins = [];
    private readonly Dictionary<string, PluginData> remoteGitPlugins = [];
    private readonly Dictionary<string, PluginData> localPrebuiltPlugins = new(PathComparer);
    private readonly Dictionary<string, PluginData> localGitPlugins = new(PathComparer);
    private readonly Dictionary<string, PluginData> folderPlugins = new(PathComparer);

    private Dictionary<string, PluginData> Plugins =>
        Enumerable
            .Empty<PluginData>()
            .Concat(remoteGitPlugins.Values)
            .Concat(remotePrebuiltPlugins.Values)
            .Concat(modPlugins.Values)
            .Concat(localGitPlugins.Values)
            .Concat(folderPlugins.Values)
            .Concat(localPrebuiltPlugins.Values)
            .Concat(localHubPlugins.Values.SelectMany(hub => hub.Values))
            .Concat(remoteHubPlugins.Values.SelectMany(hub => hub.Values))
            .GroupBy(plugin => plugin.Id)
            .ToDictionary(group => group.Key, group => group.First());

    public int Count => Plugins.Count;

    public PluginData this[string key]
    {
        get => Plugins[key];
    }

    public IEnumerable<PluginData> this[Profile key]
    {
        get => Plugins.Where(kvp => key.Contains(kvp.Key)).Select(kvp => kvp.Value);
    }

    private readonly SourcesConfig SourcesConfig;
    private readonly ProfilesConfig ProfilesConfig;
    internal readonly string LocalScanDir;

    public bool Contains(string id) => Plugins.ContainsKey(id);

    public bool TryGetPlugin(string id, out PluginData pluginData) =>
        Plugins.TryGetValue(id, out pluginData);

    public PluginList(string mainDirectory, SourcesConfig sources, ProfilesConfig profiles)
    {
        LocalScanDir = Path.Combine(mainDirectory, "Local");
        SourcesConfig = sources;
        ProfilesConfig = profiles;

        Directory.CreateDirectory(LocalScanDir);

        SplashManager.Instance?.SetText("Downloading plugin list...");
        InitRemoteList();

        if (Plugins.Count == 0)
        {
            LogFile.Warn(
                "No plugins in the plugin list. Plugin list will contain local plugins only."
            );
        }

        InitLocalList();
        LogFile.WriteLine($"Found {Plugins.Count} plugins");

        // Save changes from InitRemoteList() and InitLocalList()
        SourcesConfig.Save();

        FindPluginGroups();
        FindPluginDependencies();
    }

    /// <summary>
    /// Ensures the user is subscribed to the steam plugin.
    /// </summary>
    public void SubscribeToItem(string id)
    {
        if (
            Steam.IsInitialized
            && Plugins.TryGetValue(id, out PluginData data)
            && data is ModPlugin steam
        )
            Steam.SubscribeToItem(steam.WorkshopId);
    }

    public IEnumerable<ModPlugin> GetModPlugins(Profile profile, HashSet<ulong> ignore)
    {
        return this[profile]
            .OfType<ModPlugin>()
            .Where(mod => !ignore.Contains(mod.WorkshopId))
            .Where(mod => mod.Exists && mod.IsSupportedEnvironment());
    }

    private void LoadPluginData(PluginData plugin, PluginDataConfig config = null)
    {
        Profile current = ProfilesConfig.Current;
        config ??= current.GetData(plugin.Id);
        plugin.Description = Tools.RemoveIndent(plugin.Description);
        plugin.LoadData(config);
    }

    private void FindPluginGroups()
    {
        int groups = 0;
        foreach (
            var group in Plugins
                .Values.Where(x => !string.IsNullOrWhiteSpace(x.GroupId))
                .GroupBy(x => x.GroupId)
        )
        {
            groups++;
            foreach (PluginData data in group)
                data.Group.AddRange(group.Where(x => x != data));
        }
        if (groups > 0)
            LogFile.WriteLine($"Found {groups} plugin groups");
    }

    private void FindPluginDependencies()
    {
        foreach (PluginData plugin in Plugins.Values)
        {
            if (plugin.DependencyIds is null)
                continue;

            Dictionary<string, PluginData> dependencies = new() { { plugin.Id, plugin } };
            Stack<PluginData> toProcess = new();
            toProcess.Push(plugin);

            while (toProcess.Count > 0)
            {
                PluginData temp = toProcess.Pop();

                if (temp.DependencyIds is null)
                    continue;

                foreach (string id in temp.DependencyIds)
                {
                    if (
                        !dependencies.ContainsKey(id)
                        && Plugins.TryGetValue(id, out PluginData dependency)
                    )
                    {
                        toProcess.Push(dependency);
                        dependencies[id] = dependency;
                    }
                }
            }

            dependencies.Remove(plugin.Id);
            plugin.Dependencies.AddRange(dependencies.Values);
        }
    }

    private void AddHubPluginData(
        Dictionary<string, Dictionary<string, PluginData>> dict,
        Dictionary<string, PluginData> plugins,
        string sourceKey,
        string sourceLabel
    )
    {
        if (plugins is null)
            return;

        foreach (PluginData data in plugins.Values)
        {
            LoadPluginData(data);
            data.Source = sourceLabel;
        }
        dict[sourceKey] = plugins;
    }

    private void AddFolderPlugin(FolderSource source)
    {
        if (!Directory.Exists(source.Folder))
            return;

        string folder = Path.GetFullPath(source.Folder);
        FolderPlugin plugin = new(folder, source.File) { Source = "Folder (Local)" };
        LoadPluginData(plugin);
        folderPlugins[folder] = plugin;
    }

    private void AddMod(WorkshopSource source)
    {
        // TODO: Support fetching mod metadata from Steam

        ModPlugin modPlugin = new()
        {
            Id = source.ID.ToString(),
            FriendlyName = source.Name,
            Author = "Unknown",
            Source = "Workshop Mod",
        };

        modPlugins[modPlugin.Id] = modPlugin;
    }

    private void AddRemotePrebuilt(RemotePrebuiltSource source)
    {
        if (string.IsNullOrWhiteSpace(source.Url))
            return;

        PrebuiltPlugin plugin = new()
        {
            Id = Tools.GetStringHash(source.Url),
            FriendlyName = source.Name,
            Url = source.Url,
            Sha256 = source.Sha256,
            Source = "Prebuilt (Remote)",
        };

        remotePrebuiltPlugins[plugin.Id] = plugin;
    }

    private void InitRemoteList()
    {
        foreach (RemoteHubSource source in SourcesConfig.RemoteHubSources)
            if (source.Enabled)
                LoadRemoteHub(source, source.Trusted);

        foreach (RemoteGitSource source in SourcesConfig.RemoteGitSources)
            if (source.Enabled)
                LoadRemoteGit(source, false);

        foreach (RemotePrebuiltSource source in SourcesConfig.RemotePrebuiltSources)
            if (source.Enabled)
                AddRemotePrebuilt(source);

        foreach (WorkshopSource source in SourcesConfig.WorkshopSources)
            if (source.Enabled)
                AddMod(source);
    }

    public void RefreshSources()
    {
        UpdateRemoteList(force: true);
        UpdateLocalList();

        foreach (PrebuiltPlugin plugin in this.OfType<PrebuiltPlugin>())
            plugin.RequestRefresh();
    }

    public void UpdateRemoteList(bool force = false)
    {
        foreach (RemoteHubSource source in SourcesConfig.RemoteHubSources)
        {
            if (source.Enabled)
                LoadRemoteHub(source, force);
            else
                remoteHubPlugins.Remove(source.Repo);
        }
        foreach (string source in new List<string>(remoteHubPlugins.Keys))
            if (!SourcesConfig.RemoteHubSources.Any(x => x.Repo == source))
                remoteHubPlugins.Remove(source);

        foreach (RemoteGitSource source in SourcesConfig.RemoteGitSources)
        {
            if (source.Enabled)
                LoadRemoteGit(source, force);
            else
                remoteGitPlugins.Remove(source.Repo);
        }
        foreach (string source in new List<string>(remoteGitPlugins.Keys))
            if (!SourcesConfig.RemoteGitSources.Any(x => x.Repo == source))
                remoteGitPlugins.Remove(source);

        remotePrebuiltPlugins.Clear();
        foreach (RemotePrebuiltSource source in SourcesConfig.RemotePrebuiltSources)
            if (source.Enabled)
                AddRemotePrebuilt(source);

        foreach (WorkshopSource source in SourcesConfig.WorkshopSources)
            if (source.Enabled)
                AddMod(source);
            else
                modPlugins.Remove(source.ID.ToString());
        foreach (string source in new List<string>(modPlugins.Keys))
            if (!SourcesConfig.WorkshopSources.Any(x => x.ID.ToString() == source))
                modPlugins.Remove(source);
    }

    public void UpdateLocalList()
    {
        foreach (LocalHubSource source in SourcesConfig.LocalHubSources)
        {
            if (!Directory.Exists(source.Folder))
                continue;

            string folder = Path.GetFullPath(source.Folder);
            if (source.Enabled)
                AddLocalHub(source);
            else
                localHubPlugins.Remove(folder);
        }

        foreach (string source in new List<string>(localHubPlugins.Keys))
        {
            if (SourcesConfig.LocalHubSources.Any(x => Tools.PathsEqual(x.Folder, source)))
                continue;

            localHubPlugins.Remove(source);
        }

        localPrebuiltPlugins.Clear();
        foreach (string dll in EnumerateLocalPrebuilts())
        {
            string file = Path.GetFullPath(dll);
            PrebuiltPlugin plugin = new(file, LocalScanDir) { Source = "Prebuilt (Local)" };
            LoadPluginData(plugin);
            localPrebuiltPlugins[file] = plugin;
        }

        foreach (LocalGitSource source in SourcesConfig.LocalGitSources)
        {
            if (source.Enabled)
                LoadLocalGit(source);
            else
                localGitPlugins.Remove(source.Folder);
        }
        foreach (string source in new List<string>(localGitPlugins.Keys))
            if (!SourcesConfig.LocalGitSources.Any(x => PathComparer.Equals(x.Folder, source)))
                localGitPlugins.Remove(source);

        folderPlugins.Clear();
        foreach (FolderSource source in SourcesConfig.FolderSources)
            if (source.Enabled)
                AddFolderPlugin(source);
    }

    private IEnumerable<string> EnumerateLocalPrebuilts()
    {
        foreach (LocalPrebuiltSource source in SourcesConfig.LocalPrebuiltSources)
            if (source.Enabled && source.File is string file && Tools.IsManagedDll(file))
                yield return file;

        IEnumerable<string> files = Directory
            .EnumerateFiles(LocalScanDir, "*", SearchOption.TopDirectoryOnly)
            .Where(Tools.IsManagedDll);

        foreach (string dll in files)
            yield return dll;

        IEnumerable<string> directories = Directory.EnumerateDirectories(
            LocalScanDir,
            "*",
            SearchOption.AllDirectories
        );

        foreach (string directory in directories)
        {
            string plugin = Path.Combine(directory, PluginCache.PluginFile);
            string namedPlugin = Path.Combine(directory, Path.GetFileName(directory) + ".dll");

            string dll = File.Exists(plugin) ? plugin : namedPlugin;
            if (Tools.IsManagedDll(dll))
                yield return dll;
        }
    }

    private void LoadRemoteHub(RemoteHubSource source, bool refresh)
    {
        if (!remoteHubPlugins.TryGetValue(source.Repo, out Dictionary<string, PluginData> current))
            remoteHubPlugins.Add(source.Repo, []);

        void Load(GitRepo git)
        {
            XmlSerializer xml = new(typeof(PluginData));
            Dictionary<string, PluginData> plugins = [];
            foreach (var (path, file) in git.GetFiles())
            {
                if (!path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (ReadDescriptor(xml, file, path) is PluginData data)
                    plugins[data.Id] = data;
            }

            if (plugins.Count == 0)
                throw new InvalidDataException("No plugin descriptors found.");

            AddHubPluginData(remoteHubPlugins, plugins, source.Repo, source.Name);
        }

        (source.Hash, source.LastCheck) = LoadRemoteSource(
            source.Repo,
            source.Revision,
            source.Hash,
            refresh ? null : source.LastCheck,
            current?.Count > 0,
            Load
        );
    }

    private void LoadRemoteGit(RemoteGitSource source, bool refresh)
    {
        void Load(GitRepo git)
        {
            if (git.GetFile(source.File.TrimStart('/')) is not Blob file)
                throw new FileNotFoundException("Plugin descriptor not found.", source.File);

            XmlSerializer xml = new(typeof(PluginData));
            PluginData data = ReadDescriptor(xml, file, source.File);
            if (data is null)
                throw new InvalidDataException($"Expected a plugin descriptor in {source.File}.");

            LoadPluginData(data);
            data.Source = "Git Repo (Remote)";
            remoteGitPlugins[source.Repo] = data;
        }

        (source.Hash, source.LastCheck) = LoadRemoteSource(
            source.Repo,
            source.Revision,
            source.Hash,
            refresh ? null : source.LastCheck,
            remoteGitPlugins.ContainsKey(source.Repo),
            Load
        );
    }

    private (string Hash, DateTime? LastCheck) LoadRemoteSource(
        string repo,
        string revision,
        string pin,
        DateTime? lastCheck,
        bool loaded,
        Action<GitRepo> load
    )
    {
        string TryLoad(string target)
        {
            try
            {
                using GitRepo git = new(repo, target);
                if (!loaded || pin != git.Commit.Sha)
                    load(git);

                return git.Commit.Sha;
            }
            catch (Exception e)
            {
                LogFile.Error($"Error loading plugin data from {repo} at {target}: {e}");
                return null;
            }
        }

        bool recent =
            pin is not null
            && lastCheck is DateTime last
            && DateTime.UtcNow - last <= TimeSpan.FromHours(SourcesConfig.MaxSourceAge);

        if (recent && loaded)
            return (pin, lastCheck);

        if (recent && TryLoad(pin) is string cached)
            return (cached, lastCheck);

        if ((!recent || pin != revision) && TryLoad(revision) is string hash)
            return (hash, DateTime.UtcNow);

        if (!loaded && !recent && pin is not null && pin != revision)
            pin = TryLoad(pin) ?? pin;

        return (pin, null);
    }

    private static PluginData ReadDescriptor(XmlSerializer xml, Blob file, string path)
    {
        try
        {
            using Stream stream = file.GetContentStream();
            using XmlReader reader = XmlReader.Create(stream);
            if (!xml.CanDeserialize(reader))
                return null;

            PluginData data = (PluginData)xml.Deserialize(reader);
            if (string.IsNullOrWhiteSpace(data?.Id))
                throw new InvalidDataException($"Missing plugin ID in {path}.");

            return data;
        }
        catch (Exception e) when (e is XmlException or InvalidOperationException)
        {
            throw new InvalidDataException($"Invalid plugin descriptor in {path}.", e);
        }
    }

    private void InitLocalList()
    {
        foreach (string dll in EnumerateLocalPrebuilts())
        {
            string file = Path.GetFullPath(dll);
            PrebuiltPlugin plugin = new(file, LocalScanDir) { Source = "Prebuilt (Local)" };
            LoadPluginData(plugin);
            localPrebuiltPlugins[file] = plugin;
        }

        foreach (LocalGitSource source in SourcesConfig.LocalGitSources)
            if (source.Enabled)
                LoadLocalGit(source);

        foreach (FolderSource source in SourcesConfig.FolderSources)
            if (source.Enabled)
                AddFolderPlugin(source);

        foreach (LocalHubSource source in SourcesConfig.LocalHubSources)
            if (source.Enabled)
                AddLocalHub(source);
    }

    private void LoadLocalGit(LocalGitSource source)
    {
        try
        {
            using Repository git = new(source.Folder);
            Commit commit = GitRepo.GetLocalCommit(git, source.Revision);
            source.Name ??= new DirectoryInfo(source.Folder).Name;
            GitPlugin data;

            if (string.IsNullOrEmpty(source.File))
                data = new() { Id = source.Name, FriendlyName = source.Name };
            else
            {
                if (commit.Tree[source.File.TrimStart('/')]?.Target is not Blob file)
                    throw new FileNotFoundException("Plugin descriptor not found.", source.File);

                XmlSerializer xml = new(typeof(PluginData));
                data = ReadDescriptor(xml, file, source.File) as GitPlugin;
                if (data is null)
                    throw new InvalidDataException($"Expected a Git plugin in {source.File}.");
            }

            data.RepoId = git.Info.WorkingDirectory ?? git.Info.Path;
            data.Commit = commit.Sha;
            data.AlternateVersions = null;

            LoadPluginData(data);
            data.Source = "Git Repo (Local)";
            localGitPlugins[source.Folder] = data;
            source.Hash = commit.Sha;
        }
        catch (Exception e)
        {
            LogFile.Error(
                $"Error loading plugin data from {source.Folder} at {source.Revision}: {e}"
            );
        }
    }

    private void AddLocalHub(LocalHubSource source)
    {
        if (!Directory.Exists(source.Folder))
            return;

        string folder = Path.GetFullPath(source.Folder);
        string hash = Tools.GetFolderHash(folder, "*.xml");
        if (source.Hash is not null && source.Hash == hash && localHubPlugins.ContainsKey(folder))
            return;

        source.Hash = hash;
        AddHubPluginData(localHubPlugins, LoadLocalHub(folder), folder, source.Name);
    }

    private static Dictionary<string, PluginData> LoadLocalHub(string folder)
    {
        Dictionary<string, PluginData> newPlugins = [];

        try
        {
            XmlSerializer xml = new(typeof(PluginData));
            foreach (
                string filePath in Directory.EnumerateFiles(
                    folder,
                    "*.xml",
                    SearchOption.AllDirectories
                )
            )
            {
                using FileStream fs = File.OpenRead(filePath);
                using StreamReader entryReader = new(fs);
                try
                {
                    PluginData data = (PluginData)xml.Deserialize(entryReader);
                    newPlugins[data.Id] = data;
                }
                catch (InvalidOperationException e)
                {
                    LogFile.Error(
                        "An error occurred while reading "
                            + filePath
                            + ": "
                            + (e.InnerException ?? e)
                    );
                }
            }

            return newPlugins;
        }
        catch (Exception e)
        {
            LogFile.Error("Error while parsing whitelist: " + e);
        }

        return null;
    }

    public IEnumerator<PluginData> GetEnumerator()
    {
        return Plugins.Values.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return Plugins.Values.GetEnumerator();
    }
}
