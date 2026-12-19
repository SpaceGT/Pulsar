using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Pulsar.Shared;

namespace Pulsar.Compiler;

internal sealed class ReferenceMap(IEnumerable<string> files, IEnumerable<string> exclusions)
{
    private readonly ILookup<string, string> candidates = files.ToLookup(
        Path.GetFileNameWithoutExtension,
        StringComparer.OrdinalIgnoreCase
    );

    public string[] GetReferences(IEnumerable<string> roots)
    {
        List<string> selected = [];
        List<string> missing = [];
        HashSet<string> visited = new(exclusions ?? [], StringComparer.OrdinalIgnoreCase);
        Stack<AssemblyName> pending = new(roots.Select(name => new AssemblyName(name)));

        while (pending.Any())
        {
            AssemblyName name = pending.Pop();
            if (!visited.Add(name.Name))
                continue;

            string path = AsmResolver.ResolveFile(name, candidates[name.Name]);
            if (path is null)
            {
                missing.Add(name.Name);
                continue;
            }

            selected.Add(path);
            using var module = ModuleDefinition.ReadModule(path);
            foreach (var dependency in module.AssemblyReferences)
                pending.Push(new AssemblyName(dependency.FullName));
        }

        string assemblies = string.Join(", ", selected.Select(Path.GetFileName));
        LogFile.WriteLine($"Assembly References:\n{assemblies}");
        if (missing.Any())
            LogFile.WriteLine($"Skipped References:\n{string.Join(", ", missing)}");

        return [.. selected];
    }
}
