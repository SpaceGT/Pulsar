using System.Xml.Serialization;

namespace Pulsar.Shared.Config;

public class LocalGitSource : Source
{
    public string Folder { get; set; }
    public string Revision { get; set; } = "HEAD";
    public string File { get; set; } = "PluginHub.xml";

    [XmlIgnore]
    public string Hash { get; internal set; }
}
