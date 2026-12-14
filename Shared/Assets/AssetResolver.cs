using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using LibGit2Sharp;
using Newtonsoft.Json;
using Pulsar.Shared.Data;
using Pulsar.Shared.Network;
using SharpCompress.Archives;
using SharpCompress.Readers;

namespace Pulsar.Shared.Assets;

internal sealed class AssetResolver(PluginCache cache)
{
    public static string GetDefinitionFingerprint(IEnumerable<PluginAsset> assets) =>
        Tools.GetStringHash(JsonConvert.SerializeObject(SupportedAssets(assets)));

    public static string GetDevfolderFingerprint(IEnumerable<PluginAsset> assets, string anchor)
    {
        PluginAsset[] declarations = [.. SupportedAssets(assets)];
        StringBuilder text = new(GetDefinitionFingerprint(declarations));

        foreach (PluginAsset asset in declarations)
        {
            bool usesCache = asset.Extract || asset.EffectivePlacement == PluginAssetPlacement.Bin;
            if (string.IsNullOrWhiteSpace(asset.Path) || !usesCache)
                continue;

            string path = ResolvePath(asset, anchor);
            if (File.Exists(path))
            {
                text.Append(Tools.GetFileHash(path)).Append('\n');
                continue;
            }

            string[] files = Directory.GetFiles(path, "*", SearchOption.AllDirectories);
            foreach (string file in files.OrderBy(file => file, StringComparer.Ordinal))
            {
                string relativePath = Tools.GetRelativePath(path, file);
                string hash = Tools.GetFileHash(file);
                text.Append(relativePath).Append(':').Append(hash).Append('\n');
            }
        }

        return Tools.GetStringHash(text.ToString());
    }

    public static Dictionary<string, string> ResolveLocal(
        IEnumerable<PluginAsset> assets,
        string anchor
    )
    {
        Dictionary<string, string> result = new(StringComparer.OrdinalIgnoreCase);
        foreach (PluginAsset asset in SupportedAssets(assets))
            result.Add(asset.Name, ResolvePath(asset, anchor));
        return result;
    }

    internal static IEnumerable<PluginAsset> SupportedAssets(IEnumerable<PluginAsset> assets) =>
        (assets ?? []).Where(asset => asset.IsSupportedEnvironment());

    private static string ResolvePath(PluginAsset asset, string anchor) =>
        Path.GetFullPath(Path.Combine(anchor, asset.Path));

    public AssetResolution Resolve(
        IEnumerable<PluginAsset> assets,
        string anchor = null,
        GitRepo git = null
    )
    {
        Dictionary<string, string> result = new(StringComparer.OrdinalIgnoreCase);
        List<string> references = [];

        foreach (PluginAsset asset in SupportedAssets(assets))
        {
            bool shared = asset.Reference && asset.Visibility != PluginVisibility.Private;
            string[] existing = [];

            if (shared && Directory.Exists(cache.BinDirectory))
                existing = Directory.GetFiles(cache.BinDirectory);

            string destination;
            if (!string.IsNullOrWhiteSpace(asset.Url))
                destination = ResolveUrlAsset(asset);
            else if (git is not null)
                destination = ResolveGitAsset(asset, git);
            else
                destination = ResolveDevfolderAsset(asset, anchor);

            result.Add(asset.Name, destination);
            if (!asset.Reference)
                continue;

            foreach (string file in GetReferences(destination))
            {
                references.Add(file);
                if (!shared || existing.Contains(file))
                    continue;

                cache.SharedReferences.Add(new() { Path = file, Visibility = asset.Visibility });
            }
        }

        return new AssetResolution(result, references);
    }

    private string ResolveUrlAsset(PluginAsset asset)
    {
        if (asset.Extract)
            return ExtractTemporaryArchive(asset, file => Download(asset, file));

        string destination = GetDestination(asset, isDirectory: false);
        Download(asset, destination);
        return destination;
    }

    private string ResolveDevfolderAsset(PluginAsset asset, string anchor)
    {
        string source = ResolvePath(asset, anchor);
        if (!asset.Extract && asset.EffectivePlacement == PluginAssetPlacement.Assets)
            return source;

        if (asset.Extract)
        {
            string destination = GetDestination(asset, isDirectory: true);
            ExtractArchive(source, destination);
            return destination;
        }

        if (Directory.Exists(source))
        {
            string destination = GetDestination(asset, isDirectory: true);
            CopyDirectory(source, destination);
            return destination;
        }

        string file = GetDestination(asset, isDirectory: false);
        CopyFile(source, file);
        return file;
    }

    internal static IEnumerable<string> GetReferences(string destination)
    {
        IEnumerable<string> files = Directory.Exists(destination)
            ? Directory.EnumerateFiles(destination, "*", SearchOption.TopDirectoryOnly)
            : [destination];
        return files.Where(Tools.IsManagedDll);
    }

    private string GetDestination(PluginAsset asset, bool isDirectory)
    {
        if (asset.EffectivePlacement == PluginAssetPlacement.Assets)
            return Path.Combine(cache.AssetsDirectory, asset.Name);

        return isDirectory
            ? cache.BinDirectory
            : Path.Combine(cache.BinDirectory, asset.GetOutputFileName());
    }

    private string ResolveGitAsset(PluginAsset asset, GitRepo git)
    {
        string path = asset.Path.Trim('/');
        if (git.GetFile(path) is not Blob blob)
            return ResolveGitFolder(asset, path, git);

        void CopyAsset(string file)
        {
            CopyBlob(blob, file);
            VerifyHash(asset, file);
        }

        if (asset.Extract)
            return ExtractTemporaryArchive(asset, CopyAsset);

        string destination = GetDestination(asset, isDirectory: false);
        CopyAsset(destination);
        return destination;
    }

    private string ResolveGitFolder(PluginAsset asset, string path, GitRepo git)
    {
        var files = git.GetFiles(path);
        if (!files.Any())
            throw new FileNotFoundException($"Repository asset '{asset.Name}' was not found.");

        string directory = GetDestination(asset, isDirectory: true);
        char[] invalid = Path.GetInvalidFileNameChars();
        foreach (var (relativePath, file) in files)
        {
            string[] parts = relativePath.Split('/');
            if (parts.Any(part => part is "." or ".." || part.IndexOfAny(invalid) >= 0))
                throw new InvalidDataException($"Invalid repository asset path: {relativePath}");

            CopyBlob(file, Path.Combine(directory, relativePath));
        }

        return directory;
    }

    private static void CopyBlob(Blob blob, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        using Stream input = blob.GetContentStream();
        using FileStream output = new(destination, FileMode.CreateNew);
        input.CopyTo(output);
    }

    private static void VerifyHash(PluginAsset asset, string file)
    {
        if (string.IsNullOrWhiteSpace(asset.Sha256))
        {
            LogFile.Warn($"Asset '{asset.Name}' was loaded without a SHA-256 hash.");
            return;
        }

        string hash = Tools.GetFileHash(file);
        if (!hash.Equals(asset.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Asset '{asset.Name}' did not match its Sha256!");
    }

    private void Download(PluginAsset asset, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        Uri url = new(asset.Url, UriKind.Absolute);
        NetworkClient.DownloadAsync(url, destination).GetAwaiter().GetResult();
        VerifyHash(asset, destination);
    }

    private string ExtractTemporaryArchive(PluginAsset asset, Action<string> createArchive)
    {
        string archiveFile = Path.Combine(cache.RootDirectory, asset.GetOutputFileName());
        File.Delete(archiveFile);

        try
        {
            createArchive(archiveFile);
            string destination = GetDestination(asset, isDirectory: true);
            ExtractArchive(archiveFile, destination);
            return destination;
        }
        finally
        {
            File.Delete(archiveFile);
        }
    }

    private static void ExtractArchive(string archiveFile, string destination)
    {
        Directory.CreateDirectory(destination);
        ReaderOptions options = ReaderOptions.ForFilePath;
        ArchiveInformation information = ArchiveFactory.GetArchiveInformation(archiveFile, options);

        if (information?.SupportsRandomAccess == true)
        {
            using IArchive archive = ArchiveFactory.OpenArchive(archiveFile, options);
            archive.WriteToDirectory(destination);
            return;
        }

        using IReader reader = ReaderFactory.OpenReader(archiveFile, options);
        reader.WriteAllToDirectory(destination);
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string relativePath = Tools.GetRelativePath(source, file);
            CopyFile(file, Path.Combine(destination, relativePath));
        }
    }

    private static void CopyFile(string source, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        File.Copy(source, destination);
    }
}

internal sealed class AssetResolution(
    IReadOnlyDictionary<string, string> assets,
    IReadOnlyList<string> references
)
{
    public IReadOnlyDictionary<string, string> Assets { get; } = assets;
    public IReadOnlyList<string> References { get; } = references;
}
