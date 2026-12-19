using System;
using System.Collections.Generic;
using System.Linq;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;
using Sandbox.Graphics.GUI;
using VRage.GameServices;
using ModItem = VRage.Game.MyObjectBuilder_Checkpoint.ModItem;

namespace Pulsar.Legacy.Extensions;

internal static class ModPluginExtensions
{
    public static void Show(this ModPlugin modPlugin)
    {
        MyGuiSandbox.OpenUrl(
            $"https://steamcommunity.com/workshop/filedetails/?id={modPlugin.WorkshopId}",
            UrlOpenMode.SteamOrExternalWithConfirm
        );
    }

    public static List<ulong?> GetModOrder(this Profile profile, IEnumerable<ulong> available)
    {
        IEnumerable<ulong> ids = profile.Mods.Select(mod => mod.Id);
        if (profile.WorldModsPosition == -1)
            ids = available.Union(ids);

        List<ulong?> order = [.. ids.Select(id => (ulong?)id)];
        order.Insert(Math.Max(0, profile.WorldModsPosition), null);
        return order;
    }

    public static List<ModItem> GetMods(List<ModItem> world)
    {
        world ??= [];
        PluginList list = ConfigManager.Instance.List;
        Profile current = ConfigManager.Instance.Profiles.Current;
        HashSet<ulong> ids = [.. world.Select(mod => mod.PublishedFileId)];
        var mods = list.GetModPlugins(current, ids).ToDictionary(mod => mod.WorkshopId);
        List<ModItem> result = [];

        foreach (ulong? id in current.GetModOrder(mods.Keys))
        {
            if (id is null)
                result.AddRange(world);
            else if (mods.TryGetValue(id.Value, out ModPlugin mod))
                result.Add(mod.GetModItem());
        }

        return result;
    }

    private static ModItem GetModItem(this ModPlugin modPlugin)
    {
        ModItem modItem = new(modPlugin.WorkshopId, "Steam")
        {
            FriendlyName = modPlugin.WorkshopId.ToString(),
        };
        modItem.SetModData(new WorkshopItem(modPlugin.ModLocation));
        return modItem;
    }

    internal class WorkshopItem : MyWorkshopItem
    {
        public WorkshopItem(string folder)
        {
            Folder = folder;
        }
    }
}
