using System.Xml.Serialization;

namespace Pulsar.Protocol.Compiler;

public class InitializeCompilerRequest
{
    public string[] References { get; set; } = [];

    public string[] ExcludedReferences { get; set; } = [];

    public string[] ProbeDirectories { get; set; } = [];

    public string LogFile { get; set; }
}

public class InitializeCompilerResponse
{
    public string Error { get; set; }
}

public class CompileRequest
{
    public string AssemblyName { get; set; }

    public bool DebugBuild { get; set; }

    public string[] Flags { get; set; } = [];

    public SourceFile[] Sources { get; set; } = [];

    public string[] References { get; set; } = [];

    public PublicizeRule[] Publicize { get; set; }

    public PublicizeRule[] DoNotPublicize { get; set; }
}

public class PublicizeRule
{
    [XmlAttribute]
    public string Include { get; set; }

    [XmlAttribute]
    public bool IncludeVirtualMembers { get; set; } = true;

    [XmlAttribute]
    public bool IncludeCompilerGeneratedMembers { get; set; } = true;
}

public class SourceFile
{
    public string Name { get; set; }

    public byte[] Data { get; set; } = [];

    public string EmbedFile { get; set; }
}

public class CompileResponse
{
    public bool Success { get; set; }

    public byte[] Assembly { get; set; }

    public byte[] Symbols { get; set; }

    public CompilerDiagnostic[] Diagnostics { get; set; } = [];

    public string Error { get; set; }
}

public class CompilerDiagnostic
{
    public string Id { get; set; }

    public string Message { get; set; }

    public string Source { get; set; }

    public int Line { get; set; }

    public int Column { get; set; }
}
