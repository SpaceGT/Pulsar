using System.Collections.Generic;
using System.Linq;
using Pulsar.Shared.Data;

namespace Pulsar.Shared;

internal sealed class PluginGraph(IReadOnlyDictionary<string, PluginData> plugins)
{
    internal void Enable(Profile profile, PluginData root)
    {
        HashSet<PluginData> selected = [];
        Select(root);

        void Select(PluginData data)
        {
            var order = Resolve(data, out string error, includeMods: true);
            if (error is not null)
            {
                LogFile.Warn(error);
                return;
            }

            order.RemoveAll(x => selected.Contains(x.Plugin));

            var required = order.Select(x => x.Plugin);
            var conflicts = required.SelectMany(plugin => plugin.Group);

            if (data == root)
                foreach (PluginData other in conflicts)
                    profile.Remove(other.Id);
            else if (conflicts.Any(x => selected.Contains(x) || profile.Contains(x.Id)))
                return;

            selected.UnionWith(required);

            var suggestions = order.SelectMany(x => x.Dependencies).OfType<ModPlugin>();
            foreach (ModPlugin suggestion in suggestions)
                if (!selected.Contains(suggestion))
                    Select(suggestion);

            if (data is ModPlugin mod)
                profile.AddMod(mod.WorkshopId);
            else
                profile.AddPlugin(data.Id);
        }
    }

    internal List<(PluginData Plugin, List<PluginData> Dependencies)> Resolve(
        PluginData root,
        out string error,
        bool includeMods = false
    )
    {
        List<(PluginData, List<PluginData>)> order = [];
        HashSet<PluginData> visiting = [];
        HashSet<PluginData> resolved = [];

        error = Visit(root);
        return error is null ? order : null;

        string Visit(PluginData plugin)
        {
            if (resolved.Contains(plugin))
                return null;

            if (!visiting.Add(plugin))
                return $"Cyclic dependency on {plugin}.";

            List<PluginData> dependencies = [];
            foreach (string id in plugin.Requires ?? [])
            {
                if (string.IsNullOrWhiteSpace(id))
                    continue;

                if (!plugins.TryGetValue(id, out PluginData dependency))
                {
                    // Mod dependencies are advisory
                    if (plugin is ModPlugin || ulong.TryParse(id, out _))
                        continue;

                    return $"{plugin} requires {id}, which could not be found.";
                }

                bool mod = dependency is ModPlugin;
                if (!mod && Visit(dependency) is string failure)
                    return failure;

                if (includeMods || !mod)
                    dependencies.Add(dependency);
            }

            foreach (PluginData other in plugin.Group)
                if (resolved.Contains(other))
                    return $"{plugin} and {other} cannot be enabled together.";

            visiting.Remove(plugin);
            resolved.Add(plugin);

            if (includeMods || plugin is not ModPlugin)
                order.Add((plugin, dependencies));

            return null;
        }
    }
}
