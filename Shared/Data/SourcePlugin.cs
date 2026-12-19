using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Serialization;
using Newtonsoft.Json;
using Pulsar.Compiler;
using Pulsar.Protocol.Compiler;
using Pulsar.Shared.Assets;
using Pulsar.Shared.Config;
using Pulsar.Shared.Network;
using Pulsar.Shared.Splash;

namespace Pulsar.Shared.Data;

public abstract class SourcePlugin : PluginData
{
    public override bool IsCompiled => true;

    [XmlArray]
    [XmlArrayItem("Directory")]
    public string[] SourceDirectories { get; set; }

    public string DotNetBuild { get; set; }

    public NuGetPackageList NuGetReferences { get; set; }

    [XmlElement("Publicize")]
    public PublicizeRule[] Publicize { get; set; }

    [XmlElement("DoNotPublicize")]
    public PublicizeRule[] DoNotPublicize { get; set; }

    private protected Assembly LoadAssembly(string fingerprint, Action<PluginCache> build)
    {
        if (DotNetBuild is string project && !ConfigManager.Instance.Core.AllowDotNetBuilds)
            throw new InvalidOperationException(
                $"Building '{project}' requires AllowDotNetBuilds in config.xml."
            );

        PluginCache cache = PluginCache.Load(PluginDirectory);
        Version gameVersion = ConfigManager.Instance.GameVersion;
        fingerprint = GetBuildFingerprint(fingerprint);

        if (
            (this is FolderPlugin && DotNetBuild is not null)
            || !cache.IsValid(fingerprint, gameVersion)
        )
        {
            var lbl = SplashManager.Instance;
            lbl?.SetText(IsLocal ? $"Compiling '{FriendlyName}'" : $"Downloading '{FriendlyName}'");
            lbl?.SetBarValue(0);
            cache.Clear();

            build(cache);

            cache.Save(fingerprint, gameVersion);
            if (!IsLocal)
                Status = PluginStatus.Updated;
            lbl?.SetText($"Compiled '{FriendlyName}'");
        }
        else
            LoadAssets(cache);

        Assembly a = AsmResolver.LoadPlugin(this, cache.DllFile);
        Version = a.GetName().Version;
        return a;
    }

    private string GetBuildFingerprint(string fingerprint)
    {
        if (DotNetBuild is string project)
        {
            string host = Assembly.GetEntryAssembly().Location;
            string game = ConfigManager.Instance.GameDir;
            fingerprint = Tools.GetStringHash($"{fingerprint}\n{project}\n{host}\n{game}");
        }
        else if (Publicize is not null || DoNotPublicize is not null)
        {
            string rules = JsonConvert.SerializeObject(new { Publicize, DoNotPublicize });
            fingerprint = Tools.GetStringHash(fingerprint + rules);
        }

        foreach (var dependency in References.Values.OrderBy(x => x.Id, StringComparer.Ordinal))
        {
            Guid version = dependency.LoadedAssembly.ManifestModule.ModuleVersionId;
            fingerprint = Tools.GetStringHash(fingerprint + version);
            foreach (var item in dependency.Exports)
                if (item.Mvid is Guid mvid)
                    fingerprint = Tools.GetStringHash(fingerprint + item.Visibility + mvid);
        }

        return fingerprint;
    }

    private void LoadAssets(PluginCache cache)
    {
        foreach (var file in cache.SharedReferences)
        {
            string path = cache.GetRuntimeFile(file.Path);
            exports.Add(PluginExport.FromAssembly(this, file.Visibility, file.Path, path));
        }

        LoadAssets(cache.GetAssets(), cache.BinDirectory);
    }

    private protected void BuildProject(
        PluginCache cache,
        string folder,
        bool debug = false,
        GitRepo git = null
    )
    {
        Compiler.DotNetBuild.Run(folder, DotNetBuild, cache, debug);
        AssetResolver resolver = new(cache);
        cache.SetAssets(resolver.Resolve(Assets, folder, git).Assets);
        LoadAssets(cache);
    }

    private protected void CompileSources(
        ICompiler compiler,
        PluginCache cache,
        GitRepo git = null,
        string folder = null
    )
    {
        if (NuGetReferences?.HasPackages == true)
            InstallDependencies(compiler, cache);

        AssetResolver resolver = new(cache);
        AssetResolution resolution = resolver.Resolve(Assets, folder, git);
        foreach (string reference in resolution.References)
            compiler.TryAddDependency(reference);

        cache.SetAssets(resolution.Assets);
        LoadAssets(cache);

        foreach (var reference in SharedReferences.Values)
            if (reference.Owner != this)
                compiler.TryAddDependency(reference.CompilePath);

        foreach (PluginData dependency in References.Values)
            compiler.TryAddDependency(dependency.LoadedAssembly.Location);

        SplashManager.Instance?.SetBarValue(1);
        string assemblyName = Path.GetFileName(cache.RootDirectory);
        byte[] data = compiler.Compile(assemblyName, Publicize, DoNotPublicize, out byte[] symbols);
        string binDir = cache.BinDirectory;
        Directory.CreateDirectory(binDir);
        File.WriteAllBytes(cache.DllFile, data);

        if (symbols is not null)
        {
            string pdbFile = Path.Combine(binDir, Path.ChangeExtension(assemblyName, "pdb"));
            File.WriteAllBytes(pdbFile, symbols);
        }
    }

    private void InstallDependencies(ICompiler compiler, PluginCache cache)
    {
        NuGetRestoreResult restore = NuGetRestore.Run(NuGetReferences);

        foreach (NuGetRestoreFile file in restore.SourceFiles)
        {
            using FileStream stream = File.OpenRead(file.SourcePath);
            compiler.Load(stream, file.OutputPath);
        }

        foreach (NuGetRestoreFile file in restore.RuntimeFiles)
        {
            string newFile = Path.Combine(cache.BinDirectory, file.OutputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(newFile));
            File.Copy(file.SourcePath, newFile);
        }

        foreach (var file in restore.CompileFiles)
        {
            compiler.TryAddDependency(file.Path);
            if (file.Visibility == PluginVisibility.Private)
                continue;

            if (Tools.IsManagedDll(cache.GetRuntimeFile(file.Path)))
                cache.SharedReferences.Add(file);
        }
    }

    internal static void ClearCache()
    {
        string pluginCache = CacheDirectory;
        if (!Directory.Exists(pluginCache))
            return;

        try
        {
            LogFile.WriteLine("Deleting plugin cache because of an update");
            Directory.Delete(pluginCache, true);
        }
        catch (Exception e)
        {
            LogFile.Error("Failed to delete plugin cache: " + e);
        }
    }

    public override void InvalidateCache()
    {
        try
        {
            string directory = PluginDirectory;
            if (!Directory.Exists(directory))
                return;

            PluginCache.Load(directory).Invalidate();
            LogFile.WriteLine($"Cache for {this} was invalidated.");
        }
        catch (Exception e)
        {
            LogFile.Error("Failed to invalidate plugin cache: " + e);
        }
    }
}
