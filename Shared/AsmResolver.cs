using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Pulsar.Shared.Data;
#if NETCOREAPP
using System.Runtime.Loader;
#endif

namespace Pulsar.Shared;

public static class AsmResolver
{
    private static readonly Dictionary<(Assembly, string), Assembly> preloaders = [];
    private static readonly ConcurrentDictionary<(string, string), Assembly> rewriters = new();
    private static Dictionary<string, PluginExport> globals = [];

#if NETFRAMEWORK
    private static readonly ConcurrentDictionary<Assembly, PluginData> plugins = new();

    static AsmResolver()
    {
        AppDomain.CurrentDomain.AssemblyResolve += ResolvePlugin;
    }
#endif

    internal static void SetGlobals(IEnumerable<PluginExport> references)
    {
        globals = references.ToDictionary(item => item.Name, StringComparer.OrdinalIgnoreCase);
    }

    public static void EnableGameProbing(string directory)
    {
        Assembly ResolveGame(object sender, ResolveEventArgs args)
        {
            AssemblyName name = new(args.Name);
            string targetPath = Path.Combine(directory, name.CultureName ?? "", name.Name);

#if NETFRAMEWORK
            if (ResolveShared(globals, name) is Assembly shared)
                return shared;
#endif

            if (Matches(name, targetPath + ".dll"))
                return Assembly.LoadFrom(targetPath + ".dll");

            if (Matches(name, targetPath + ".exe"))
                return Assembly.LoadFrom(targetPath + ".exe");

            // Preloaders may inject references to themselves into game assemblies
            if (preloaders.TryGetValue((args.RequestingAssembly, args.Name), out var preloader))
                return preloader;

            // Rewriters may inject references to themselves into mod / script assemblies
            if (
                args.RequestingAssembly?.GetName().Name is string script
                && rewriters.TryGetValue((script, args.Name), out var rewriter)
            )
                return rewriter;

            return null;
        }

#if NETCOREAPP
        AssemblyLoadContext.Default.Resolving += (_, name) => ResolveShared(globals, name);
#endif
        AppDomain.CurrentDomain.AssemblyResolve += ResolveGame;
    }

    internal static string ResolveFile(AssemblyName name, IEnumerable<string> files)
    {
        foreach (string file in files)
        {
            if (GetAssemblyName(file) is not AssemblyName candidate)
                continue;

            if (name.Version is null)
                name = candidate;

            if (Matches(name, candidate))
                return file;
        }

        return null;
    }

    private static bool Matches(AssemblyName name, string path) =>
        GetAssemblyName(path) is AssemblyName candidate && Matches(name, candidate);

    private static AssemblyName GetAssemblyName(string path)
    {
        if (!File.Exists(path))
            return null;

        try
        {
            return AssemblyName.GetAssemblyName(path);
        }
        catch (BadImageFormatException)
        {
            return null;
        }
    }

    private static bool Matches(AssemblyName name, AssemblyName candidate)
    {
        byte[] token = name.GetPublicKeyToken();

        if (
            !name.Name.Equals(candidate.Name, StringComparison.OrdinalIgnoreCase)
            || name.CultureName is not null && name.CultureName != candidate.CultureName
            || token is { Length: > 0 } && !token.SequenceEqual(candidate.GetPublicKeyToken())
        )
            return false;

#if NETFRAMEWORK
        // Handle CLR binding redirects
        AppDomain domain = AppDomain.CurrentDomain;
        AssemblyName effective = new(domain.ApplyPolicy(name.FullName));

        if (effective.Version != name.Version)
            return candidate.Version == effective.Version;

        if (domain.ApplyPolicy(candidate.FullName) != candidate.FullName)
            return false;
#endif

        return name.Version is null || candidate.Version >= name.Version;
    }

    internal static void LoadPatched(string path, IEnumerable<MethodInfo> patches)
    {
        Assembly game = Assembly.LoadFrom(path);
        foreach (MethodInfo patch in patches)
        {
            Assembly preloader = patch.DeclaringType.Assembly;
            preloaders[(game, preloader.FullName)] = preloader;
#if NETFRAMEWORK
            // CLR sometimes omits the requesting assembly
            preloaders[(null, preloader.FullName)] = preloader;
#endif
        }
    }

    public static void AddRewriter(string script, Assembly rewriter) =>
        rewriters[(script, rewriter.FullName)] = rewriter;

    internal static Assembly LoadPlugin(PluginData plugin, string path)
    {
        path = Path.GetFullPath(path);
#if NETFRAMEWORK
        return LoadPrivate(plugin, path);
#else
        PluginLoadContext context = new(plugin, Path.GetDirectoryName(path));
        return context.LoadFromAssemblyPath(path);
#endif
    }

    private static Assembly ResolveDependency(PluginData plugin, AssemblyName name)
    {
        if (plugin.References.TryGetValue(name.Name, out PluginData dependency))
        {
            Assembly assembly = dependency.LoadedAssembly;
            return Matches(name, assembly.GetName()) ? assembly : null;
        }

        return ResolveShared(plugin.SharedReferences, name);
    }

    private static Assembly ResolveShared(
        IReadOnlyDictionary<string, PluginExport> files,
        AssemblyName name
    )
    {
        if (!files.TryGetValue(name.Name, out var item) || !Matches(name, item.FilePath))
            return null;

#if NETFRAMEWORK
        return LoadPrivate(item.Owner, item.FilePath);
#else
        var context = AssemblyLoadContext.GetLoadContext(item.Owner.LoadedAssembly);
        return context.LoadFromAssemblyPath(item.FilePath);
#endif
    }

#if NETFRAMEWORK
    private static Assembly LoadPrivate(PluginData plugin, string path)
    {
        Assembly assembly = Assembly.LoadFile(path);
        plugins[assembly] = plugin;
        return assembly;
    }

    private static Assembly ResolvePlugin(object sender, ResolveEventArgs args)
    {
        if (
            args.RequestingAssembly is null
            || !plugins.TryGetValue(args.RequestingAssembly, out PluginData plugin)
        )
            return null;

        AssemblyName name = new(args.Name);
        if (ResolveDependency(plugin, name) is Assembly dependency)
            return dependency;

        string directory = Path.GetDirectoryName(args.RequestingAssembly.Location);
        string path = Path.Combine(directory, name.CultureName ?? "", name.Name + ".dll");
        return Matches(name, path) ? LoadPrivate(plugin, path) : ResolveShared(globals, name);
    }
#else
    private sealed class PluginLoadContext(PluginData plugin, string directory)
        : AssemblyLoadContext(plugin.Id)
    {
        private static readonly Dictionary<string, string> framework = new(
            StringComparer.OrdinalIgnoreCase
        );

        static PluginLoadContext()
        {
            const string core = "Microsoft.NETCore.App.deps.json";
            const string desktop = "Microsoft.WindowsDesktop.App.deps.json";
            string deps = (string)AppContext.GetData("APP_CONTEXT_DEPS_FILES");
            string assemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES");
            HashSet<string> directories = [];

            foreach (string file in deps.Split(';'))
                if (Path.GetFileName(file) is core or desktop)
                    directories.Add(Path.GetDirectoryName(file));

            foreach (string file in assemblies.Split(Path.PathSeparator))
                if (directories.Contains(Path.GetDirectoryName(file)))
                    framework[Path.GetFileNameWithoutExtension(file)] = file;
        }

        protected override Assembly Load(AssemblyName name)
        {
            if (framework.TryGetValue(name.Name, out string file) && Matches(name, file))
                return null;

            if (ResolveDependency(plugin, name) is Assembly dependency)
                return dependency;

            string path = Path.Combine(directory, name.CultureName ?? "", name.Name + ".dll");
            return Matches(name, path) ? LoadFromAssemblyPath(path) : ResolveShared(globals, name);
        }
    }
#endif
}
