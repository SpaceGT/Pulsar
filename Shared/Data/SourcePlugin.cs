using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Serialization;
using Pulsar.Compiler;
using Pulsar.Shared.Assets;
using Pulsar.Shared.Config;
using Pulsar.Shared.Network;
using Pulsar.Shared.Splash;

namespace Pulsar.Shared.Data;

public abstract class SourcePlugin : PluginData
{
    public override bool IsCompiled => true;

    public NuGetPackageList NuGetReferences { get; set; }

    [XmlElement("Asset")]
    public PluginAsset[] Assets { get; set; }

    private static string CacheDirectory =>
        Path.Combine(ConfigManager.Instance.PulsarDir, "Plugins");
    private string PluginDirectory => Path.Combine(CacheDirectory, Tools.GetStringHash(Id));

    private protected Assembly LoadAssembly(
        string fingerprint,
        Func<ICompiler, PluginCache, AssetResolution> loadSources,
        bool debug = false
    )
    {
        PluginCache cache = PluginCache.Load(PluginDirectory);
        Version gameVersion = ConfigManager.Instance.GameVersion;

        foreach (var dependency in References.Values.OrderBy(x => x.Id, StringComparer.Ordinal))
        {
            Guid version = dependency.LoadedAssembly.ManifestModule.ModuleVersionId;
            fingerprint = Tools.GetStringHash(fingerprint + version);
        }

        if (!cache.IsValid(fingerprint, gameVersion))
        {
            var lbl = SplashManager.Instance;
            lbl?.SetText(IsLocal ? $"Compiling '{FriendlyName}'" : $"Downloading '{FriendlyName}'");
            lbl?.SetBarValue(0);
            cache.Clear();

            ICompiler compiler = Tools.Compiler.Create(debug);
            AssetResolution resolution = loadSources(compiler, cache);
            foreach (string reference in resolution.References)
                compiler.TryAddDependency(reference);

            foreach (PluginData dependency in References.Values)
                compiler.TryAddDependency(dependency.LoadedAssembly.Location);

            lbl?.SetBarValue(1);
            string assemblyName = Path.GetFileName(cache.RootDirectory);
            byte[] data = compiler.Compile(assemblyName, out byte[] symbols);
            string binDir = cache.BinDirectory;
            Directory.CreateDirectory(binDir);
            File.WriteAllBytes(cache.DllFile, data);

            if (symbols is not null)
            {
                string pdbFile = Path.Combine(binDir, Path.ChangeExtension(assemblyName, "pdb"));
                File.WriteAllBytes(pdbFile, symbols);
            }

            cache.SetAssets(resolution.Assets);
            cache.Save(fingerprint, gameVersion);
            if (!IsLocal)
                Status = PluginStatus.Updated;
            lbl?.SetText($"Compiled '{FriendlyName}'");
        }

        namedAssets = cache.GetAssets();
        Assembly a = AsmResolver.LoadPlugin(this, cache.DllFile);
        Version = a.GetName().Version;
        return a;
    }

    private protected AssetResolution LoadDependencies(
        ICompiler compiler,
        PluginCache cache,
        GitRepo git = null,
        string folder = null
    )
    {
        if (NuGetReferences?.HasPackages == true)
            InstallDependencies(compiler, cache.BinDirectory);

        AssetResolver resolver = new(cache);
        return resolver.Resolve(Assets, folder, git);
    }

    private void InstallDependencies(ICompiler compiler, string binDir)
    {
        NuGetRestoreResult restore = NuGetRestore.Run(NuGetReferences);

        foreach (string file in restore.CompileFiles)
            compiler.TryAddDependency(file);

        foreach (NuGetRestoreFile file in restore.SourceFiles)
        {
            using FileStream stream = File.OpenRead(file.SourcePath);
            compiler.Load(stream, file.OutputPath);
        }

        foreach (NuGetRestoreFile file in restore.RuntimeFiles)
        {
            string newFile = Path.Combine(binDir, file.OutputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(newFile));
            File.Copy(file.SourcePath, newFile);
        }
    }

    public static void ClearCache()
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
