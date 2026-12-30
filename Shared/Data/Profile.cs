using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Xml.Serialization;

namespace Pulsar.Shared.Data;

public class Profile
{
    public string Key => Tools.CleanFileName(Name);
    public string Name { get; set; }

    [XmlArrayItem("Plugin")]
    public List<Plugin> Plugins { get; set; } = [];

    [XmlArrayItem("Mod")]
    public List<Mod> Mods { get; set; } = [];

    [DefaultValue(-1)]
    public int WorldModsPosition { get; set; } = -1;

    public Profile() { }

    internal Profile(string name)
    {
        Name = name;
    }

    public bool Contains(string id) => GetPluginIDs().Contains(id);

    internal IEnumerable<string> GetPluginIDs() =>
        Plugins.Select(plugin => plugin.Id).Concat(Mods.Select(mod => mod.Id.ToString()));

    public string GetDescription()
    {
        int plugins = Plugins.Count;
        int mods = Mods.Count;

        List<string> infoItems = [];
        if (plugins > 0)
            infoItems.Add(plugins > 1 ? $"{plugins} plugins" : "1 plugin");
        if (mods > 0)
            infoItems.Add(mods > 1 ? $"{mods} mods" : "1 mod");

        return string.Join(", ", infoItems);
    }

    public Plugin GetPlugin(string id) => Plugins.Find(plugin => plugin.Id == id);

    internal Plugin AddPlugin(string id)
    {
        if (GetPlugin(id) is Plugin existing)
            return existing;

        Plugin plugin = new() { Id = id };
        Plugins.Add(plugin);
        return plugin;
    }

    internal void AddMod(ulong id)
    {
        Mod mod = new() { Id = id };
        if (!Mods.Contains(mod))
            Mods.Add(mod);
    }

    public void Remove(string id)
    {
        Plugins.RemoveAll(plugin => plugin.Id == id);
        if (!ulong.TryParse(id, out ulong workshopId))
            return;

        int index = Mods.FindIndex(mod => mod.Id == workshopId);
        if (index < 0)
            return;

        Mods.RemoveAt(index);
        if (index < WorldModsPosition)
            WorldModsPosition--;
    }

    internal bool Validate()
    {
        if (WorldModsPosition < -1 || WorldModsPosition > Mods.Count)
            return false;

        return Name is not null
            && Mods.All(mod => mod is { Id: > 0 })
            && Mods.Distinct().Count() == Mods.Count
            && Plugins.All(plugin => !string.IsNullOrWhiteSpace(plugin?.Id))
            && Plugins.Select(plugin => plugin.Id).Distinct().Count() == Plugins.Count;
    }

    public record Plugin
    {
        [XmlAttribute]
        public string Id { get; set; }
        public string SelectedVersion { get; set; }

        [DefaultValue(true)]
        public bool DebugBuild { get; set; } = true;
    }

    public record Mod
    {
        [XmlAttribute]
        public ulong Id { get; set; }
    }
}
