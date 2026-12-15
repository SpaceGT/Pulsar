using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Pulsar.Shared.Assets;
using Pulsar.Shared.Config;

namespace Pulsar.Shared.Data;

public class PrebuiltPlugin : PluginData
{
    public override bool IsLocal => true;
    public override bool IsCompiled => false;

    public string Dll;

    private PrebuiltPlugin() { }

    public PrebuiltPlugin(string dll, string localRoot)
    {
        Dll = dll;

        Id = GetId(dll, localRoot);
        FriendlyName = Path.GetFileNameWithoutExtension(Id);

        Status = PluginStatus.None;
        (Runtimes, Platforms) = GetEnvironment(dll);

        string dataFile = Path.ChangeExtension(Dll, ".xml");
        // FIXME: Fallback for legacy naming convention
        dataFile = File.Exists(dataFile) ? dataFile : Dll + ".xml";
        ReadDataFile(dataFile);
    }

    public static string ValidateFile(string file, out string name)
    {
        string localRoot = ConfigManager.Instance.List.LocalPluginDir;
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

    public override Assembly GetAssembly()
    {
        string directory = Path.GetDirectoryName(Path.GetFullPath(Dll));
        LoadAssets(AssetResolver.ResolveLocal(Assets, directory), directory);

        if (File.Exists(Dll))
        {
            Assembly a = AsmResolver.LoadPlugin(this, Dll);
            Version = a.GetName().Version;
            return a;
        }
        return null;
    }

    public override void UpdateProfile(Profile draft, bool enabled)
    {
        base.UpdateProfile(draft, enabled);

        if (enabled)
            draft.Local.Add(Id);
    }
}
