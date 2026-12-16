using System;
using System.IO;
using Pulsar.Protocol.Compiler;

namespace Pulsar.Compiler;

public interface ICompilerFactory : IDisposable
{
    void Init();
    ICompiler Create(bool debugBuild = false, string[] flags = null);
}

public interface ICompiler
{
    void Load(Stream s, string name, string embedFile = null);
    void TryAddDependency(string dll);
    byte[] Compile(
        string assemblyName,
        PublicizeRule[] publicize,
        PublicizeRule[] doNotPublicize,
        out byte[] symbols
    );
}
