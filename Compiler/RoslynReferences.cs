using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.CodeAnalysis;
using Mono.Cecil;

namespace Pulsar.Compiler;

internal class RoslynReferences : DefaultAssemblyResolver
{
    public static RoslynReferences Instance = new();
    public readonly Dictionary<string, PortableExecutableReference> AllReferences = new(
        StringComparer.OrdinalIgnoreCase
    );

    public void GenerateAssemblyList(string[] files)
    {
        foreach (string file in files)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            AllReferences.Add(name, MetadataReference.CreateFromFile(file));
        }
    }

    public override AssemblyDefinition Resolve(
        AssemblyNameReference name,
        ReaderParameters parameters
    )
    {
        if (!AllReferences.TryGetValue(name.Name, out var reference))
            throw new AssemblyResolutionException(name);

        parameters.AssemblyResolver = this;
        return AssemblyDefinition.ReadAssembly(reference.FilePath, parameters);
    }
}
