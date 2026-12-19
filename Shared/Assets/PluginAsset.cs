using System;
using System.ComponentModel;
using System.Xml.Serialization;

namespace Pulsar.Shared.Assets;

public sealed class PluginAsset
{
    public const string ReservedAssetFolder = "AssetFolder";

    [XmlAttribute]
    public string Name { get; set; }

    [XmlAttribute]
    public string Path { get; set; }

    [XmlAttribute]
    public string Url { get; set; }

    [XmlAttribute]
    public string Sha256 { get; set; }

    [XmlAttribute]
    [DefaultValue(PluginAssetPlacement.Assets)]
    public PluginAssetPlacement Placement { get; set; }

    [XmlAttribute]
    [DefaultValue(false)]
    public bool Extract { get; set; }

    [XmlAttribute]
    [DefaultValue(false)]
    public bool Reference { get; set; }

    [XmlAttribute]
    [DefaultValue(PluginVisibility.Private)]
    public PluginVisibility Visibility { get; set; }

    [XmlAttribute]
    public string FileName { get; set; }

    [XmlAttribute]
    public string Platforms { get; set; }

    [XmlAttribute]
    public string Runtimes { get; set; }

    [XmlIgnore]
    public PluginAssetPlacement EffectivePlacement =>
        Reference ? PluginAssetPlacement.Bin : Placement;

    internal bool IsSupportedEnvironment() => Tools.IsSupportedEnvironment(Runtimes, Platforms);

    internal string GetOutputFileName()
    {
        if (!string.IsNullOrWhiteSpace(FileName))
            return FileName;

        string path;
        if (!string.IsNullOrWhiteSpace(Path))
            path = Path;
        else
            path = new Uri(Url).LocalPath;

        return System.IO.Path.GetFileName(path);
    }
}

public enum PluginAssetPlacement
{
    Assets = 0,

    Bin = 1,
}
