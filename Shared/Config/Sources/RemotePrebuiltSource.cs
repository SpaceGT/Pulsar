namespace Pulsar.Shared.Config;

public class RemotePrebuiltSource : Source
{
    public string Url { get; set; }
    public string Sha256 { get; set; }
    public bool Trusted { get; set; }
}
