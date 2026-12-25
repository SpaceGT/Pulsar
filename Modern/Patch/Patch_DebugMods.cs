using HarmonyLib;
using Keen.VRage.Library.Collections.Readers;
using Keen.VRage.Scripting;
using Keen.VRage.Scripting.Compilation;
using Microsoft.CodeAnalysis.CSharp;
using Pulsar.Shared;
using Pulsar.Shared.Arguments;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace Pulsar.Modern.Patch;

[HarmonyPatchCategory("Early")]
[HarmonyPatch(
    typeof(ScriptCompiler),
    nameof(ScriptCompiler.CompileAsync),
    [
        typeof(string),
        typeof(IEnumerable<Script>),
        typeof(ListReader<ScriptExtensionInput>),
        typeof(ICompilationDescriptor),
        typeof(CancellationToken),
    ]
)]
internal static class Patch_DebugMods
{
    public static bool Prepare() => Flags.Current.DebugMods;

    public static void Prefix(ICompilationDescriptor descriptor)
    {
        if (
            descriptor is not CompilationDescriptorBase compilation
            || compilation.Target != ScriptingTarget.GameMod
        )
            return;

        compilation.EnableDebugging();

        CSharpParseOptions options = descriptor.ParseOptions;
        IEnumerable<string> symbols = options.PreprocessorSymbolNames.Append("DEBUG").Distinct();
        options = options.WithPreprocessorSymbols(symbols);

        string propertyName = nameof(CompilationDescriptorBase.ParseOptions);
        PropertyInfo property = typeof(CompilationDescriptorBase).GetProperty(propertyName);
        property.SetValue(compilation, options);
    }
}
