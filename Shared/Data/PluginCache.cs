using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Xml.Serialization;
using Pulsar.Shared.Config;

namespace Pulsar.Shared.Data;

[XmlRoot("CacheManifest")]
public sealed class PluginCache
{
    internal const string PluginFile = "plugin.dll";
    private const string ManifestFile = "manifest.xml";
    private const string RefreshFile = "refresh.flag";
    private const string AssetsFolder = "Assets";
    private const string BuildFolder = "Build";
    private const string BinFolder = "Bin";

    public string Fingerprint { get; set; }
    public string ETag { get; set; }

    public List<CachedReference> SharedReferences { get; set; } = [];

    public string Runtime { get; set; }

    public string RuntimeIdentifier { get; set; }

    public string PulsarVersion { get; set; }

    public string GameVersion { get; set; }

    [XmlArrayItem("Asset")]
    public CachedAsset[] Assets { get; set; } = [];

    internal string RootDirectory { get; private set; }

    internal string AssetsDirectory => Path.Combine(RootDirectory, AssetsFolder);

    internal string BuildDirectory => Path.Combine(RootDirectory, BuildFolder);

    internal string BinDirectory => Path.Combine(RootDirectory, BinFolder);

    internal string DllFile => Path.Combine(BinDirectory, PluginFile);

    private string ManifestPath => Path.Combine(RootDirectory, ManifestFile);

    internal static PluginCache Load(string rootDirectory)
    {
        rootDirectory = Path.GetFullPath(rootDirectory);
        Directory.CreateDirectory(rootDirectory);

        PluginCache cache = new();
        string manifest = Path.Combine(rootDirectory, ManifestFile);

        if (File.Exists(manifest))
        {
            XmlSerializer serializer = new(typeof(PluginCache));
            try
            {
                using Stream file = File.OpenRead(manifest);
                cache = (PluginCache)serializer.Deserialize(file);
            }
            catch (Exception e)
            {
                LogFile.WriteLine("Error while loading plugin cache: " + e);
                cache = new();
            }
        }

        cache.RootDirectory = rootDirectory;
        return cache;
    }

    internal bool IsValid(string fingerprint, Version gameVersion)
    {
        Version pulsarVersion = Assembly.GetEntryAssembly().GetName().Version;

        if (
            !File.Exists(DllFile)
            || Fingerprint != fingerprint
            || Runtime != RuntimeInformation.FrameworkDescription
            || RuntimeIdentifier != Tools.RuntimeIdentifier
            || PulsarVersion != pulsarVersion.ToString()
        )
            return false;

        if (gameVersion is not null && GameVersion != gameVersion.ToString())
            return false;

        foreach (var reference in SharedReferences)
            if (!File.Exists(reference.FullPath) || !File.Exists(GetRuntimeFile(reference.Path)))
                return false;

        return Assets.All(asset => File.Exists(asset.FullPath) || Directory.Exists(asset.FullPath));
    }

    internal static DateTime? GetLastCheck(string directory)
    {
        string path = Path.Combine(directory, ManifestFile);
        return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : null;
    }

    internal static void RequestRefresh(string directory)
    {
        if (File.Exists(Path.Combine(directory, ManifestFile)))
            File.Create(Path.Combine(directory, RefreshFile)).Dispose();
    }

    internal bool IsFresh(int maxAge) =>
        DateTime.UtcNow - GetLastCheck(RootDirectory) <= TimeSpan.FromHours(maxAge)
        && !File.Exists(Path.Combine(RootDirectory, RefreshFile));

    internal bool TryReuse(string etag)
    {
        if (etag is null || etag != ETag)
            return false;

        File.SetLastWriteTimeUtc(ManifestPath, DateTime.UtcNow);
        File.Delete(Path.Combine(RootDirectory, RefreshFile));
        return true;
    }

    internal void Clear()
    {
        Invalidate();
        Assets = [];
        SharedReferences.Clear();

        if (Directory.Exists(AssetsDirectory))
            Directory.Delete(AssetsDirectory, true);

        if (Directory.Exists(BuildDirectory))
            Directory.Delete(BuildDirectory, true);

        if (Directory.Exists(BinDirectory))
            Directory.Delete(BinDirectory, true);
    }

    internal void Save(string fingerprint, Version gameVersion, string etag = null)
    {
        Version pulsarVersion = Assembly.GetEntryAssembly().GetName().Version;

        Fingerprint = fingerprint;
        ETag = etag;
        GameVersion = gameVersion?.ToString();
        Runtime = RuntimeInformation.FrameworkDescription;
        RuntimeIdentifier = Tools.RuntimeIdentifier;
        PulsarVersion = pulsarVersion.ToString();

        XmlSerializer serializer = new(typeof(PluginCache));
        using Stream file = File.Create(ManifestPath);
        serializer.Serialize(file, this);
    }

    internal string GetRuntimeFile(string reference) =>
        Path.Combine(BinDirectory, Path.GetFileName(reference));

    internal void AddSharedReference(string path, PluginVisibility visibility) =>
        SharedReferences.Add(new() { Path = GetRelativePath(path), Visibility = visibility });

    internal void SetAssets(IReadOnlyDictionary<string, string> assets)
    {
        CachedAsset Create(string name, string path)
        {
            if (Tools.GetRelativePath(RootDirectory, path) is not null)
                path = GetRelativePath(path);

            return new() { Name = name, Path = path };
        }

        Assets = [.. assets.Select(item => Create(item.Key, item.Value))];
    }

    internal Dictionary<string, string> GetAssets() =>
        Assets.ToDictionary(
            asset => asset.Name,
            asset => asset.FullPath,
            StringComparer.OrdinalIgnoreCase
        );

    internal void Invalidate()
    {
        Fingerprint = null;
        File.Delete(ManifestPath);
        File.Delete(Path.Combine(RootDirectory, RefreshFile));
    }

    private static string GetRelativePath(string path) =>
        Tools.GetRelativePath(ConfigManager.Instance.DataDir, path) ?? path;

    private static string GetFullPath(string path) =>
        string.IsNullOrEmpty(path) ? null : Path.Combine(ConfigManager.Instance.DataDir, path);

    public sealed class CachedReference
    {
        public string Path { get; set; }
        public PluginVisibility Visibility { get; set; }
        internal string FullPath => GetFullPath(Path);
    }

    public sealed class CachedAsset
    {
        public string Name { get; set; }
        public string Path { get; set; }
        internal string FullPath => GetFullPath(Path);
    }
}
