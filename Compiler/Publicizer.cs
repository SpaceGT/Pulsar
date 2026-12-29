using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Mono.Cecil;
using Pulsar.Protocol.Compiler;

namespace Pulsar.Compiler;

internal sealed class Publicizer
{
    private readonly PublicizeRule assemblyRule;
    private readonly HashSet<string> included = [];
    private readonly HashSet<string> excluded = [];
    private readonly bool legacy;

    public Publicizer(IEnumerable<PublicizeRule> includes, IEnumerable<PublicizeRule> excludes)
    {
        foreach (var rule in includes)
        {
            int index = rule.Include.IndexOf(':');
            if (index < 0)
                assemblyRule = rule;
            else
                included.Add(rule.Include.Substring(index + 1));
        }

        legacy = assemblyRule is null && included.Count == 0;
        if (legacy)
            assemblyRule = new()
            {
                IncludeCompilerGeneratedMembers = false,
                IncludeVirtualMembers = false,
            };

        foreach (var rule in excludes)
        {
            int index = rule.Include.IndexOf(':');
            if (index < 0)
                assemblyRule = null;
            else
                excluded.Add(rule.Include.Substring(index + 1));
        }
    }

    public bool TryPublicize(
        MetadataReference reference,
        IAssemblyResolver resolver,
        out MetadataReference result
    )
    {
        result = null;
        if (assemblyRule is null && included.Count == 0)
            return false;

        string path = ((PortableExecutableReference)reference).FilePath;
        var reader = new ReaderParameters { AssemblyResolver = resolver };
        using var definition = AssemblyDefinition.ReadAssembly(path, reader);

        foreach (var module in definition.Modules)
        foreach (var type in module.GetTypes())
            PublicizeMembers(type);

        // SE2 uses mixed mode assemblies, so we need to add ModuleAttributes.ILOnly
        // to the module attributes so it can write the file. We don't care about the
        // non .NET parts of the assemblies for publicizing, so this is fine
        definition.MainModule.Attributes |= ModuleAttributes.ILOnly;

        using MemoryStream stream = new();
        definition.Write(stream);
        stream.Position = 0;

        result = MetadataReference.CreateFromStream(stream);
        return true;
    }

    private void PublicizeMembers(TypeDefinition type)
    {
        string name = type.FullName.Replace('/', '+');
        bool includeAll = assemblyRule is not null && !excluded.Contains(name);
        bool includeType = included.Contains(name) && !excluded.Contains(name);

        bool ShouldPublicize(IMemberDefinition member)
        {
            if (included.Count == 0 && excluded.Count == 0)
                return includeAll && IsIncluded(member);

            string path = name + "." + member.Name;
            if (excluded.Contains(path))
                return false;

            if (included.Contains(path))
            {
                includeType = true;
                return true;
            }

            return includeAll && IsIncluded(member);
        }

        foreach (var field in type.Fields)
            if (ShouldPublicize(field))
                field.IsPublic = true;

        foreach (var method in type.Methods)
            if (!method.IsGetter && !method.IsSetter && ShouldPublicize(method))
                method.IsPublic = true;

        foreach (var property in type.Properties)
        {
            if (!ShouldPublicize(property))
                continue;

            bool allowVirtual =
                legacy
                || assemblyRule?.IncludeVirtualMembers == true
                || included.Contains(name + "." + property.Name);
            PublicizeAccessor(property.GetMethod, allowVirtual);
            PublicizeAccessor(property.SetMethod, allowVirtual);
        }

        if (includeType)
            for (var parent = type; parent is not null; parent = parent.DeclaringType)
                PublicizeType(parent);
        else if (includeAll && IsIncluded(type))
            PublicizeType(type);
    }

    private static void PublicizeType(TypeDefinition type)
    {
        if (type.IsNested)
            type.IsNestedPublic = true;
        else
            type.IsPublic = true;
    }

    private static void PublicizeAccessor(MethodDefinition method, bool allowVirtual)
    {
        if (method is not null && (allowVirtual || !method.IsVirtual))
            method.IsPublic = true;
    }

    private bool IsIncluded(IMemberDefinition member)
    {
        if (!assemblyRule.IncludeVirtualMembers && member is MethodDefinition { IsVirtual: true })
            return false;

        if (assemblyRule.IncludeCompilerGeneratedMembers)
            return true;

        const string generated = "System.Runtime.CompilerServices.CompilerGeneratedAttribute";
        return !member.CustomAttributes.Any(attr => attr.AttributeType.FullName == generated);
    }
}
