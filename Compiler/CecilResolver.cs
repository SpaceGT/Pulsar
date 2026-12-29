using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Mono.Cecil;

namespace Pulsar.Compiler;

internal class CecilResolver(Compilation compilation) : DefaultAssemblyResolver
{
    public override AssemblyDefinition Resolve(
        AssemblyNameReference name,
        ReaderParameters parameters
    )
    {
        var symbol = compilation.SourceModule.ReferencedAssemblySymbols.FirstOrDefault(asm =>
            asm.Name.Equals(name.Name, StringComparison.OrdinalIgnoreCase)
        );

        if (
            symbol is null
            || compilation.GetMetadataReference(symbol) is not PortableExecutableReference reference
        )
            throw new AssemblyResolutionException(name);

        parameters.AssemblyResolver = this;
        return AssemblyDefinition.ReadAssembly(reference.FilePath, parameters);
    }
}
