using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Serialization;
using Mono.Cecil;
using Pulsar.Shared.Assets;
using Pulsar.Shared.Config;
using Pulsar.Shared.Network;

namespace Pulsar.Shared.Data;

public class PrebuiltPlugin : PluginData
{
    public override bool IsLocal => Dll is not null;
    public override bool IsCompiled => false;

    public string Url { get; set; }
    public string Sha256 { get; set; }
    internal bool Trusted { get; set; }

    [XmlIgnore]
    public Uri DownloadUrl => GetUrl(Url);

    [XmlIgnore]
    public string Dll;

    public PrebuiltPlugin() { }

    internal PrebuiltPlugin(string dll, string localRoot)
    {
        Dll = dll;

        Id = GetId(dll, localRoot);
        FriendlyName = Path.GetFileNameWithoutExtension(Id);

        Status = PluginStatus.None;
        (Runtimes, Platforms) = GetEnvironment(dll);

        ReadDataFile(GetDataFile(dll));
    }

    public static string ValidateFile(string file, out string name)
    {
        string localRoot = ConfigManager.Instance.List.LocalScanDir;
        name = GetId(file, localRoot);

        if (Tools.GetRelativePath(localRoot, file) is not null)
            return "The Local folder is reserved for automatic discovery.";

        return Tools.IsManagedDll(file) ? null : "Select a managed DLL.";
    }

    private static string GetId(string dll, string localRoot)
    {
        string directory = Path.GetDirectoryName(dll);
        if (
            Path.GetFileName(dll) == PluginCache.PluginFile
            && !Tools.PathsEqual(directory, localRoot)
        )
            return Path.GetFileName(directory) + ".dll";

        return Path.GetFileName(dll);
    }

    private static string GetDataFile(string dll)
    {
        string dataFile = Path.ChangeExtension(dll, ".xml");
        // FIXME: Fallback for legacy naming convention
        return File.Exists(dataFile) ? dataFile : dll + ".xml";
    }

    private static (string runtimes, string platforms) GetEnvironment(string dll)
    {
        const string platformAttribute = "System.Runtime.Versioning.TargetPlatformAttribute";

        using var assembly = AssemblyDefinition.ReadAssembly(dll);
        var references = assembly.MainModule.AssemblyReferences;

        string runtimes = null;
        if (references.Any(r => r.Name == "System.Runtime"))
            runtimes = "CoreCLR";
        else if (references.Any(r => r.Name == "mscorlib"))
            runtimes = "CLR;Mono";

        string platforms = null;
        foreach (var attribute in assembly.CustomAttributes)
        {
            if (attribute.AttributeType.FullName != platformAttribute)
                continue;

            string name = (string)attribute.ConstructorArguments[0].Value;
            if (name.StartsWith("Windows", StringComparison.OrdinalIgnoreCase))
                platforms = "Windows";

            break;
        }

        return (runtimes, platforms);
    }

    protected override Assembly GetAssembly()
    {
        string dll = Dll ?? Download();
        string directory = Path.GetDirectoryName(Path.GetFullPath(dll));
        LoadAssets(AssetResolver.ResolveLocal(Assets, directory), directory);

        if (File.Exists(dll))
        {
            Assembly a = AsmResolver.LoadPlugin(this, dll);
            Version = a.GetName().Version;
            return a;
        }
        return null;
    }

    public static DateTime? GetLastCheck(RemotePrebuiltSource source)
    {
        if (string.IsNullOrWhiteSpace(source.Url))
            return null;

        // Cache path coupled to PluginList.AddRemotePrebuilt
        string id = Tools.GetStringHash(source.Url);
        string name = string.IsNullOrWhiteSpace(source.Name) ? id : source.Name;
        return PluginCache.GetLastCheck(GetPluginDirectory(id, name));
    }

    private static Uri GetUrl(string url)
    {
        if (
            !Uri.TryCreate(url, UriKind.Absolute, out Uri uri)
            || uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp
            || string.IsNullOrWhiteSpace(Path.GetFileName(uri.LocalPath))
        )
            return null;

        return uri;
    }

    public static Uri Validate(string url, string sha256)
    {
        if (GetUrl(url) is not Uri uri)
            throw new InvalidDataException("Expected an HTTP or HTTPS URL for a DLL or ZIP.");

        if (
            !string.IsNullOrWhiteSpace(sha256)
            && (sha256.Length != 64 || !sha256.All(Uri.IsHexDigit))
        )
            throw new InvalidDataException("Expected a SHA-256 hash with 64 hexadecimal digits.");

        return uri;
    }

    internal void RequestRefresh()
    {
        if (!IsLocal && string.IsNullOrWhiteSpace(Sha256))
            PluginCache.RequestRefresh(PluginDirectory);
    }

    private string Download()
    {
        Uri url = Validate(Url, Sha256);
        PluginCache cache = PluginCache.Load(PluginDirectory);
        string dll = cache.DllFile;
        string sha256 = string.IsNullOrWhiteSpace(Sha256) ? null : Sha256.ToLowerInvariant();
        string fingerprint = Tools.GetStringHash($"{url.AbsoluteUri}\n{sha256}");
        bool valid = File.Exists(dll) && cache.Fingerprint == fingerprint + Tools.GetFileHash(dll);

        if (CheckForUpdate(cache, url, valid, out string etag))
        {
            cache.Clear();

            bool zip = url.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
            PluginAsset release = new()
            {
                Name = Id,
                Url = url.AbsoluteUri,
                Sha256 = sha256,
                Extract = zip,
                Placement = PluginAssetPlacement.Bin,
                FileName = zip ? "release.zip" : PluginCache.PluginFile,
            };
            AssetResolver resolver = new(cache);
            resolver.ResolveUrlAsset(release);

            if (!Tools.IsManagedDll(dll))
                throw new InvalidDataException("Expected a managed plugin.dll.");

            string dllHash = zip || sha256 is null ? Tools.GetFileHash(dll) : sha256;
            cache.Save(fingerprint + dllHash, ConfigManager.Instance.GameVersion, etag);
            Status = PluginStatus.Updated;
        }

        Assets ??= ReadDescriptor(GetDataFile(dll))?.Assets;
        return dll;
    }

    private bool CheckForUpdate(PluginCache cache, Uri url, bool valid, out string etag)
    {
        etag = null;
        bool pinned = !string.IsNullOrWhiteSpace(Sha256);

        if (valid && pinned)
            return false;

        if (valid && !Trusted && cache.IsFresh(ConfigManager.Instance.Sources.MaxSourceAge))
            return false;

        try
        {
            if (!pinned)
                etag = NetworkClient.GetETagAsync(url).GetAwaiter().GetResult();
        }
        catch (Exception e) when (valid)
        {
            LogFile.Warn($"Failed to check {Id}, using cached version: {e}");
            return false;
        }

        return !valid || !cache.TryReuse(etag);
    }
}
