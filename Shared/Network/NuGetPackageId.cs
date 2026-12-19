using System.ComponentModel;
using System.Xml.Serialization;
using NuGet.Packaging.Core;
using NuGet.Versioning;

namespace Pulsar.Shared.Network;

public class NuGetPackageId
{
    [XmlElement]
    public string Name { get; set; }

    [XmlAttribute("Include")]
    public string NameAttribute
    {
        get => Name;
        set => Name = value;
    }

    [XmlElement]
    public string Version { get; set; }

    [XmlAttribute]
    [DefaultValue(PluginVisibility.Private)]
    public PluginVisibility Visibility { get; set; }

    [XmlAttribute]
    public string Platforms { get; set; }

    [XmlAttribute]
    public string Runtimes { get; set; }

    [XmlAttribute("Version")]
    public string VersionAttribute
    {
        get => Version;
        set => Version = value;
    }

    internal bool TryGetIdentity(out PackageIdentity id)
    {
        id = null;
        if (
            !Tools.IsSupportedEnvironment(Runtimes, Platforms)
            || string.IsNullOrWhiteSpace(Name)
            || string.IsNullOrWhiteSpace(Version)
        )
            return false;

        if (!NuGetVersion.TryParse(Version, out NuGetVersion version))
            return false;

        id = new PackageIdentity(Name, version);
        return true;
    }
}
