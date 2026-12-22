#nullable enable
using System.Collections.Generic;
using System.Linq;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Steam.UGC;
using Pulsar.Modern.Loader;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Components;

/// <summary>
/// Updates configured Steam Workshop mod plugins on startup using the DCS-injected
/// <see cref="SteamUGCServiceComponent"/>. Kept optional because builds with Workshop disabled
/// (such as the SE2 Playtest) do not register <see cref="SteamUGCServiceComponent"/> on the Engine.
/// </summary>
internal sealed class PulsarWorkshopComponent : CoreSceneComponent
{
    [Service]
    private SteamUGCServiceComponent? _steamUgc;

    [Init]
    private void Init()
    {
        if (_steamUgc is null)
            return;

        PluginList list = ConfigManager.Instance.List;
        Profile current = ConfigManager.Instance.Profiles.Current;
        IEnumerable<ulong> steamIDs = list.GetModPlugins(current, []).Select(x => x.WorkshopId);
        SteamMods.Update(_steamUgc, steamIDs);
    }
}
