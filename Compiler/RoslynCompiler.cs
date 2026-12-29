using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Text;
using Pulsar.Protocol.Compiler;

namespace Pulsar.Compiler;

internal class RoslynCompiler(CompileRequest request)
{
    private readonly List<Source> source = [];
    private readonly Dictionary<string, MetadataReference> customReferences = new(
        StringComparer.OrdinalIgnoreCase
    );
    private static readonly Dictionary<string, MetadataReference> globalReferences = new(
        StringComparer.OrdinalIgnoreCase
    );

    public static void GenerateAssemblyList(string[] files)
    {
        foreach (string file in files)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            globalReferences.Add(name, MetadataReference.CreateFromFile(file));
        }
    }

    public CompileResponse Compile()
    {
        LoadSources();
        LoadReferences();

        var references = globalReferences
            .Where(kv => !customReferences.ContainsKey(kv.Key))
            .Select(kv => kv.Value)
            .Concat(customReferences.Values);

        CSharpCompilation compilation = CSharpCompilation.Create(
            request.AssemblyName,
            syntaxTrees: source.Select(x => x.Tree),
            references: references,
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: request.DebugBuild
                    ? OptimizationLevel.Debug
                    : OptimizationLevel.Release,
                concurrentBuild: request.ConcurrentBuild,
                allowUnsafe: true
            )
        );

        compilation = RoslynPublicizer.Apply(compilation, request);

        using MemoryStream pdb = new();
        using MemoryStream ms = new();

        // write IL code into memory
        EmitResult result;
        if (request.DebugBuild)
        {
            result = compilation.Emit(
                ms,
                pdb,
                embeddedTexts: source.Where(x => x.Text is not null).Select(x => x.Text),
                options: new EmitOptions(
                    debugInformationFormat: DebugInformationFormat.PortablePdb,
                    pdbFilePath: Path.ChangeExtension(request.AssemblyName, "pdb")
                )
            );
        }
        else
        {
            result = compilation.Emit(ms);
        }

        if (!result.Success)
            return GetErrors(result.Diagnostics);

        return new CompileResponse
        {
            Success = true,
            Assembly = ms.ToArray(),
            Symbols = request.DebugBuild ? pdb.ToArray() : null,
        };
    }

    private void LoadSources()
    {
        CSharpParseOptions options = CSharpParseOptions
            .Default.WithLanguageVersion(LanguageVersion.CSharp15)
            .WithPreprocessorSymbols(request.Flags ?? []);

        foreach (SourceFile file in request.Sources ?? [])
            source.Add(new(file, options));
    }

    private void LoadReferences()
    {
        foreach (string dll in request.References ?? [])
            TryAddDependency(dll);
    }

    private void TryAddDependency(string dll)
    {
        if (
            Path.HasExtension(dll)
            && Path.GetExtension(dll).Equals(".dll", StringComparison.OrdinalIgnoreCase)
            && File.Exists(dll)
        )
        {
            try
            {
                MetadataReference reference = MetadataReference.CreateFromFile(dll);
                if (reference is not null)
                {
                    string assemblyName = AssemblyName.GetAssemblyName(dll).Name;
                    customReferences[assemblyName] = reference;
                }
            }
            catch { }
        }
    }

    private CompileResponse GetErrors(IEnumerable<Diagnostic> diagnostics)
    {
        IEnumerable<CompilerDiagnostic> failures = diagnostics
            .Where(diagnostic =>
                diagnostic.IsWarningAsError || diagnostic.Severity == DiagnosticSeverity.Error
            )
            .Select(GetError);

        return new CompileResponse { Success = false, Diagnostics = [.. failures] };
    }

    private CompilerDiagnostic GetError(Diagnostic diagnostic)
    {
        Location location = diagnostic.Location;
        Source item = source.FirstOrDefault(x => x.Tree == location.SourceTree);
        LinePosition pos = location.GetLineSpan().StartLinePosition;

        return new CompilerDiagnostic
        {
            Id = diagnostic.Id,
            Message = diagnostic.GetMessage(),
            Source = item?.Name,
            Line = pos.Line + 1,
            Column = pos.Character + 1,
        };
    }

    private class Source
    {
        public string Name { get; }
        public SyntaxTree Tree { get; }
        public EmbeddedText Text { get; }

        public Source(SourceFile source, CSharpParseOptions options)
        {
            Name = source.Name;
            bool includeText = source.EmbedFile is not null;
            using MemoryStream stream = new(source.Data ?? []);
            SourceText text = SourceText.From(stream, canBeEmbedded: includeText);

            if (includeText)
            {
                Text = EmbeddedText.FromSource(source.EmbedFile, text);
                Tree = CSharpSyntaxTree.ParseText(text, options, source.EmbedFile);
            }
            else
            {
                Tree = CSharpSyntaxTree.ParseText(text, options);
            }
        }
    }
}
