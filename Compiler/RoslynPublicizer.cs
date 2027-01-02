using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Newtonsoft.Json;
using Pulsar.Protocol.Compiler;

namespace Pulsar.Compiler;

internal static class RoslynPublicizer
{
    private const string AttributeName =
        "System.Runtime.CompilerServices.IgnoresAccessChecksToAttribute";

    private static readonly Dictionary<(string, string), MetadataReference> cache = [];

    public static CSharpCompilation Apply(CSharpCompilation compilation, CompileRequest request)
    {
        HashSet<string> attributes = [];
        foreach (var attribute in compilation.Assembly.GetAttributes())
        {
            if (attribute.AttributeClass?.ToString() != AttributeName)
                continue;

            if (attribute.ConstructorArguments.FirstOrDefault().Value is string name)
                attributes.Add(name);
        }

        if (attributes.Count == 0 && request.Publicize is null)
            return compilation;

        using CecilResolver resolver = new(compilation);
        var includes = (request.Publicize ?? []).ToLookup(GetAssemblyName);
        var excludes = (request.DoNotPublicize ?? []).ToLookup(GetAssemblyName);
        var references = compilation.References.ToArray();
        StringBuilder source = new();

        for (int i = 0; i < references.Length; i++)
        {
            if (compilation.GetAssemblyOrModuleSymbol(references[i]) is not IAssemblySymbol asm)
                continue;

            string name = asm.Name;
            if (!includes.Contains(name) && !attributes.Contains(name))
                continue;

            string path = ((PortableExecutableReference)references[i]).FilePath;
            var rules = new { Includes = includes[name], Excludes = excludes[name] };
            var key = (path, JsonConvert.SerializeObject(rules));

            if (!cache.TryGetValue(key, out MetadataReference reference))
            {
                Publicizer publicizer = new(rules.Includes, rules.Excludes);
                if (!publicizer.TryPublicize(path, resolver, out reference))
                    continue;

                cache.Add(key, reference);
            }

            references[i] = reference;

            if (attributes.Add(name))
            {
                string literal = SymbolDisplay.FormatLiteral(name, true);
                source.AppendLine($"[assembly: global::{AttributeName}({literal})]");
            }
        }

        compilation = compilation.WithReferences(references);
        if (source.Length == 0)
            return compilation;

        if (compilation.Assembly.GetTypeByMetadataName(AttributeName) is null)
            source.AppendLine(
                """
                namespace System.Runtime.CompilerServices
                {
                    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
                    internal sealed class IgnoresAccessChecksToAttribute : Attribute
                    {
                        public IgnoresAccessChecksToAttribute(string assemblyName) { }
                    }
                }
                """
            );

        var options = (CSharpParseOptions)compilation.SyntaxTrees.FirstOrDefault()?.Options;
        var tree = CSharpSyntaxTree.ParseText(source.ToString(), options, encoding: Encoding.UTF8);
        return compilation.AddSyntaxTrees(tree);
    }

    private static string GetAssemblyName(PublicizeRule rule)
    {
        if (string.IsNullOrWhiteSpace(rule.Include))
            throw new InvalidDataException("A publicizer rule requires an assembly name.");

        return rule.Include.Split(':')[0];
    }
}
