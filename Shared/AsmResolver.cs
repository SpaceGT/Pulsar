using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Pulsar.Shared.Data;
#if NETFRAMEWORK
using System.Collections.Concurrent;
#else
using System.Runtime.Loader;
#endif

namespace Pulsar.Shared;

public static class AsmResolver
{
    private static readonly Dictionary<(Assembly, string), Assembly> preloaders = [];

#if NETFRAMEWORK
    private static readonly ConcurrentDictionary<Assembly, PluginData> plugins = new();

    static AsmResolver()
    {
        AppDomain.CurrentDomain.AssemblyResolve += ResolvePlugin;
    }
#endif

    public static void EnableGameProbing(string directory)
    {
        Assembly ResolveGame(object sender, ResolveEventArgs args)
        {
            AssemblyName name = new(args.Name);
            string targetPath = Path.Combine(directory, name.CultureName ?? "", name.Name);

            if (Matches(name, targetPath + ".dll"))
                return Assembly.LoadFrom(targetPath + ".dll");

            if (Matches(name, targetPath + ".exe"))
                return Assembly.LoadFrom(targetPath + ".exe");

            // Preloaders may inject references to themselves into game assemblies
            preloaders.TryGetValue((args.RequestingAssembly, args.Name), out Assembly preloader);
            return preloader;
        }

        AppDomain.CurrentDomain.AssemblyResolve += ResolveGame;
    }

    private static bool Matches(AssemblyName name, string path)
    {
        if (!File.Exists(path))
            return false;

        AssemblyName candidate;
        try
        {
            candidate = AssemblyName.GetAssemblyName(path);
        }
        catch (BadImageFormatException)
        {
            return false;
        }

        return Matches(name, candidate);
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
        if (!plugin.References.TryGetValue(name.Name, out PluginData dependency))
            return null;

        Assembly assembly = dependency.LoadedAssembly;
        return Matches(name, assembly.GetName()) ? assembly : null;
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
        return Matches(name, path) ? LoadPrivate(plugin, path) : null;
    }
#else
    private sealed class PluginLoadContext(PluginData plugin, string directory)
        : AssemblyLoadContext(plugin.Id)
    {
        protected override Assembly Load(AssemblyName name)
        {
            if (ResolveDependency(plugin, name) is Assembly dependency)
                return dependency;

            string path = Path.Combine(directory, name.CultureName ?? "", name.Name + ".dll");
            return Matches(name, path) ? LoadFromAssemblyPath(path) : null;
        }
    }
#endif
}
