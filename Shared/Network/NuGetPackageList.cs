using System.Linq;
using System.Xml.Serialization;

namespace Pulsar.Shared.Network;

public class NuGetPackageList
{
    [XmlElement("PackageReference")]
    public NuGetPackageId[] PackageIds { get; set; }

    internal bool HasPackages => PackageIds?.Any(x => x.TryGetIdentity(out _)) == true;

    internal string GetFingerprint()
    {
        if (!HasPackages)
            return null;

        var packages = PackageIds
            .Select(x => x.TryGetIdentity(out var id) ? (id.Id, id.Version, x.Visibility) : default)
            .Where(x => x.Id is not null)
            .OrderBy(x => x.Id, System.StringComparer.OrdinalIgnoreCase)
            .Select(x => $"{x.Id}@{x.Version}:{x.Visibility}");

        return Tools.GetStringHash(string.Join("\n", packages));
    }
}
