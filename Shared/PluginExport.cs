using System;
using Mono.Cecil;
using Pulsar.Shared.Data;

namespace Pulsar.Shared;

public enum PluginVisibility
{
    Private,
    Public,
    Global,
}

internal sealed class PluginExport(
    PluginData owner,
    PluginVisibility visibility,
    string name,
    string path
)
{
    public PluginData Owner { get; } = owner;
    public PluginVisibility Visibility { get; } = visibility;
    public string Name { get; } = name;
    public string FilePath { get; } = path;
    public string CompilePath { get; private set; }
    public Guid? Mvid { get; private set; }
    public bool IsAsset => CompilePath is null;

    public static PluginExport FromAssembly(
        PluginData owner,
        PluginVisibility visibility,
        string file,
        string path
    )
    {
        using var assembly = AssemblyDefinition.ReadAssembly(file);
        string name = assembly.Name.Name;
        Guid mvid = assembly.MainModule.Mvid;

        return new(owner, visibility, name, path) { CompilePath = file, Mvid = mvid };
    }
}
