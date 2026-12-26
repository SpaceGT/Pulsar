using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Keen.VRage.Library.Threading;
using Keen.VRage.Steam.UGC;
using Pulsar.Shared;
using Steamworks;

namespace Pulsar.Modern.Loader;

internal static class SteamMods
{
    // This may need to be changed depending on if mod loading changes
    [SuppressMessage("Interoperability", "CA1416", Justification = "Handled by SE Linux port")]
    public static void Update(SteamUGCServiceComponent steamService, IEnumerable<ulong> ids)
    {
        if (steamService is null || !Steam.IsInitialized || !ids.Any())
            return;

        LogFile.WriteLine($"Updating {ids.Count()} workshop items");

        Parallel.ForEach(
            ids,
            delegate(ulong id)
            {
                try
                {
                    steamService.DownloadItem(new PublishedFileId_t(id));
                }
                catch (Exception ex)
                {
                    LogFile.Error($"An error occurred while updating workshop items: {ex}");
                }
            }
        );
    }
}
