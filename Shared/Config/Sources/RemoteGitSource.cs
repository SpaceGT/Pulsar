using System;
using System.Xml.Serialization;

namespace Pulsar.Shared.Config;

public class RemoteGitSource : Source
{
    public string Repo { get; set; }

    [XmlElement("Branch")]
    public string Revision { get; set; }

    public string File { get; set; }
    public DateTime? LastCheck { get; set; }
    public string Hash { get; set; }
    public bool Trusted { get; set; }
}
