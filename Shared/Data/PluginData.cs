using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using System.Xml.Serialization;
using FuzzySharp;
using Pulsar.Compiler;
using Pulsar.Protocol.Interface;
using Pulsar.Shared.Arguments;
using Pulsar.Shared.Assets;
using Pulsar.Shared.Config;

namespace Pulsar.Shared.Data;

[XmlInclude(typeof(GitPlugin))]
[XmlInclude(typeof(ModPlugin))]
[XmlInclude(typeof(PrebuiltPlugin))]
public abstract class PluginData : IEquatable<PluginData>
{
    public string Source;
    public abstract bool IsLocal { get; }
    public abstract bool IsCompiled { get; }

    [XmlIgnore]
    public Version Version { get; protected set; }

    [XmlIgnore]
    public virtual PluginStatus Status { get; set; } = PluginStatus.None;
    public virtual string StatusString => GetStatus().status;
    public string StatusReason => GetStatus().reason;

    public virtual string Id { get; set; }

    public string FriendlyName { get; set; } = "Unknown";

    public bool Hidden { get; set; } = false;

    public string GroupId { get; set; }

    public string Tooltip { get; set; }

    public string Author { get; set; }

    public string Description { get; set; }

    public string Runtimes { get; set; }

    public string Platforms { get; set; }

    [XmlArray]
    [XmlArrayItem("Id")]
    public string[] Requires { get; set; }

    [XmlArray]
    [XmlArrayItem("Id")]
    public string[] DependencyIds
    {
        get => Requires;
        set => Requires ??= value;
    }

    public bool ShouldSerializeDependencyIds() => false;

    [XmlElement("Asset")]
    public PluginAsset[] Assets { get; set; }

    [XmlIgnore]
    public bool Enabled => ConfigManager.Instance.Profiles.Current.Contains(Id);

    internal List<PluginData> Dependencies { get; } = [];
    internal List<PluginData> Group { get; } = [];
    internal Assembly LoadedAssembly { get; private set; }
    internal Dictionary<string, PluginData> References { get; } =
        new(StringComparer.OrdinalIgnoreCase);

    private protected static string CacheDirectory =>
        Path.Combine(ConfigManager.Instance.PulsarDir, "Plugins");
    private protected string PluginDirectory => GetPluginDirectory(Id, FriendlyName);

    private protected static string GetPluginDirectory(string id, string friendlyName)
    {
        string hash = Tools.GetStringHash(id).Substring(0, 8);
        string name = new((friendlyName ?? "").Where(char.IsLetterOrDigit).Take(32).ToArray());
        string folder = name.Length == 0 ? hash : $"{name}-{hash}";
        return Path.Combine(CacheDirectory, folder);
    }

    private Dictionary<string, string> namedAssets = [];
    private protected readonly List<PluginExport> exports = [];
    internal IReadOnlyList<PluginExport> Exports => exports;
    internal IReadOnlyDictionary<string, PluginExport> SharedReferences { get; private set; }

    protected PluginData() { }

    /// <summary>
    /// Loads the user settings into the plugin.
    /// </summary>
    internal virtual void LoadData(Profile.Plugin config) { }

    private protected void ReadDataFile(string file, Action<SourcePlugin> load = null)
    {
        try
        {
            if (ReadDescriptor(file) is not PluginData plugin)
                return;

            Id = plugin.Id ?? Id;
            FriendlyName = plugin.FriendlyName;
            Tooltip = plugin.Tooltip;
            Author = plugin.Author;
            Description = plugin.Description;
            Runtimes = plugin.Runtimes ?? Runtimes;
            Platforms = plugin.Platforms ?? Platforms;
            Requires = plugin.Requires;
            Assets = plugin.Assets;

            if (plugin is SourcePlugin source)
                load?.Invoke(source);
        }
        catch (Exception e)
        {
            LogFile.Error($"Error while reading the xml file {file} for {this}: {e}");
        }
    }

    private protected PluginData ReadDescriptor(string file)
    {
        if (!File.Exists(file))
            return null;

        XmlSerializer xml = new(typeof(PluginData));
        using StreamReader reader = File.OpenText(file);
        PluginData plugin = (PluginData)xml.Deserialize(reader);

        if (plugin is SourcePlugin || this is PrebuiltPlugin && plugin is PrebuiltPlugin)
            return plugin;

        throw new InvalidDataException($"Invalid plugin descriptor for {this}.");
    }

    private protected void LoadAssets(Dictionary<string, string> assets, string binDir)
    {
        namedAssets = assets;
        foreach (var asset in AssetResolver.SupportedAssets(Assets))
        {
            if (asset.Visibility == PluginVisibility.Private)
                continue;

            string path = namedAssets[asset.Name];
            if (!namedAssets.Comparer.Equals(asset.Name, PluginAsset.ReservedAssetFolder))
                exports.Add(new(this, asset.Visibility, asset.Name, path));

            if (!IsCompiled && asset.Reference)
                foreach (string file in AssetResolver.GetReferences(path))
                    exports.Add(PluginExport.FromAssembly(this, asset.Visibility, file, file));
        }

        ImportDependencies(binDir);
    }

    private void ImportDependencies(string binDir)
    {
        Dictionary<string, PluginExport> assets = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, PluginExport> references = new(StringComparer.OrdinalIgnoreCase);
        var imports = References.Values.SelectMany(data => data.exports);

        foreach (var item in exports.Concat(imports.OrderBy(item => item.Visibility)))
        {
            string name = item.Name;
            bool asset = item.IsAsset;
            var target = asset ? assets : references;

            if (target.TryGetValue(name, out var other))
            {
                if (
                    other.Owner == this
                    || other.Visibility != item.Visibility
                    || other.Owner == item.Owner
                )
                    continue;

                string message = $"Both {other.Owner} and {item.Owner} provide {name}";
                throw new InvalidDataException(message);
            }

            if (asset && namedAssets.ContainsKey(name))
                continue;

            if (!asset && item.Owner != this && File.Exists(Path.Combine(binDir, name + ".dll")))
                continue;

            target.Add(name, item);
        }

        SharedReferences = references;
        foreach (var item in assets.Values)
            namedAssets.Add(item.Name, item.FilePath);
    }

    internal static void ShareGlobals(IEnumerable<PluginData> plugins)
    {
        var globals = plugins
            .SelectMany(data => data.exports)
            .Where(item => item.Visibility == PluginVisibility.Global)
            .ToArray();

        var assets = GetGlobals(globals.Where(item => item.IsAsset)).ToArray();
        AsmResolver.SetGlobals(GetGlobals(globals.Where(item => !item.IsAsset)));

        foreach (var plugin in plugins)
        foreach (var asset in assets)
            if (!plugin.namedAssets.ContainsKey(asset.Name))
                plugin.namedAssets.Add(asset.Name, asset.FilePath);
    }

    private static IEnumerable<PluginExport> GetGlobals(IEnumerable<PluginExport> items)
    {
        foreach (var group in items.GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
        {
            var item = group.First();
            var conflict = group.FirstOrDefault(other => other.Owner != item.Owner);

            if (conflict is null)
                yield return item;
            else
                LogFile.Warn($"Both {item.Owner} and {conflict.Owner} provide {item.Name}");
        }
    }

    protected abstract Assembly GetAssembly();

    internal virtual bool TryLoadAssembly(out Assembly a)
    {
        if (!IsSupportedEnvironment() || Status == PluginStatus.Error)
        {
            a = null;
            return false;
        }

        try
        {
            // Get the file path
            a = GetAssembly();
            if (Status == PluginStatus.Blocked)
                return false;

            if (a is null)
            {
                LogFile.Error($"Failed to load {this}");
                Error();
                return false;
            }

            LoadedAssembly = a;
            return true;
        }
        catch (Exception e)
        {
            string name = ToString();

            if (e is AggregateException aggEx)
            {
                LogFile.Error($"Failed to build {name}:");
                foreach (var ex in aggEx.InnerExceptions)
                {
                    LogFile.Error(ex.Message);
                }

                Error();
                a = null;

                return false;
            }

            LogFile.Error($"Failed to load {name} because of an error: {e}");
            if (e is MemberAccessException)
            {
                LogFile.Error($"Is {name} up to date?");
                InvalidateCache();
            }

            if (e is NotSupportedException && e.Message.Contains("loadFromRemoteSources"))
                Error(
                    $"The plugin {name} was blocked by windows. "
                        + "Please unblock the file in the dll file properties."
                );
            else if (e is HttpRequestException or TaskCanceledException)
                Status = PluginStatus.Network;
            else
                Error();
            a = null;
            return false;
        }
    }

    public bool IsSupportedEnvironment() => GetStatus().supported;

    public string GetTooltip()
    {
        if (StatusReason is string reason)
            return reason;

        string tip = FriendlyName;
        if (!string.IsNullOrWhiteSpace(Tooltip))
            tip += "\n" + Tooltip;

        return tip;
    }

    private (string status, string reason, bool supported) GetStatus()
    {
        if (!Tools.IsSupportedValue(Platforms, Tools.Platform))
            return ("Platform", Requires(Platforms, Tools.Platform), false);

        if (!Tools.IsSupportedValue(Runtimes, Tools.Runtime))
            return ("Runtime", Requires(Runtimes, Tools.Runtime), false);

        if (this is SourcePlugin { DotNetBuild: not null } && !DotNetBuild.IsAvailable)
            return ("SDK", "Requires the .NET SDK", false);

        if (Status == PluginStatus.Network)
            return ("Network!", "Network request failed.\nSee info.log.", true);

        if (Status == PluginStatus.Updated)
            return ("Updated", "The plugin was updated", true);

        if (Status == PluginStatus.Error)
            return ("Error!", "Plugin error.\nSee info.log for details.", true);

        if (Status == PluginStatus.Blocked)
            return ("Blocked!", "The plugin was blocked from loading", true);

        return ("", null, true);

        static string Requires(string values, string current)
        {
            string required = string.Join(" or ", Tools.GetSupportedValues(values));
            return $"Requires {required}.\nYou are running {current}.";
        }
    }

    public override bool Equals(object obj)
    {
        return Equals(obj as PluginData);
    }

    public bool Equals(PluginData other)
    {
        return other is not null && Id == other.Id;
    }

    public override int GetHashCode()
    {
        return 2108858624 + EqualityComparer<string>.Default.GetHashCode(Id);
    }

    public static bool operator ==(PluginData left, PluginData right)
    {
        return EqualityComparer<PluginData>.Default.Equals(left, right);
    }

    public static bool operator !=(PluginData left, PluginData right)
    {
        return !(left == right);
    }

    public override string ToString()
    {
        bool hasName =
            !string.IsNullOrWhiteSpace(FriendlyName)
            && FriendlyName != "Unknown"
            && FriendlyName != Id;

        return hasName ? $"{FriendlyName} ({Id})" : Id;
    }

    public void Error(string msg = null)
    {
        Status = PluginStatus.Error;
        if (Flags.Current.CheckAllPlugins)
            return;
        msg ??=
            $"The plugin '{this}' caused an error. "
            + "It is recommended that you disable this plugin and restart. "
            + "The game may be unstable beyond this point. ";

        if (LogFile.GameLog?.Exists() ?? false)
            msg +=
                "See info.log or the game log for details.\n\n"
                + "Would you like to open the Space Engineers and Pulsar logs?";
        else
            msg += "See info.log for details.\n\nWould you like to open the Pulsar log?";

        PromptResult result = Tools.ShowMessageBox(msg, PromptButtons.YesNo, PromptIcon.Error);

        if (result != PromptResult.Yes)
            return;

        if (LogFile.GameLog?.Exists() ?? false)
            LogFile.GameLog.Open();

        LogFile.Open();
    }

    public long Rank(string query)
    {
        string[] terms = ProcessQuery(query);
        return StrictRank(terms) * (long)int.MaxValue + FuzzyRank(terms);
    }

    public bool MatchName(string query)
    {
        string[] terms = ProcessQuery(query);
        return terms.Contains(FriendlyName.ToUpperInvariant());
    }

    private static string[] ProcessQuery(string query) =>
        [.. query.Split([';']).Select(x => x.Trim().ToUpperInvariant()).Where(x => x.Length > 0)];

    private int StrictRank(string[] terms)
    {
        int? Score(string value)
        {
            if (value is null)
                return null;

            int score = 0;
            foreach (string term in terms)
                if (value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 1;

            return score;
        }

        int nameScore = (int)Score(FriendlyName);
        int? authorScore = Score(Author);
        int? sourceScore = Score(Source);

        return GetFinalScore([nameScore, authorScore, sourceScore]);
    }

    private int FuzzyRank(string[] terms)
    {
        const double penalty = 0.25;

        int? Score(string value, Func<string, string, int> func)
        {
            if (value is null)
                return null;

            int score = 0;
            foreach (string term in terms)
                score += func(term.ToUpperInvariant(), value.ToUpperInvariant());

            return score;
        }

        int nameScore = (int)Score(FriendlyName, Fuzz.PartialRatio);
        int? authorScore = Score(Author, Fuzz.Ratio);
        int? sourceScore = Score(Source, Fuzz.Ratio);
        int? tooltipScore = Score(Tooltip, Fuzz.TokenSetRatio);

        return GetFinalScore([nameScore, authorScore, sourceScore, tooltipScore], penalty);
    }

    private static int GetFinalScore(int?[] scores, double? penalty = null)
    {
        int placeholder = 0;
        if (penalty.HasValue)
            placeholder = (int)(scores.Where(x => x.HasValue).Average(x => x.Value) * penalty);
        int rank = scores.Select(x => x ?? placeholder).Sum();
        return rank;
    }

    public virtual void UpdateProfile(Profile profile, bool enabled)
    {
        if (enabled)
        {
            foreach (PluginData other in Group)
                other.UpdateProfile(profile, false);

            foreach (PluginData other in Dependencies)
                if (!other.Dependencies.Contains(this))
                    other.UpdateProfile(profile, true);

            if (this is ModPlugin mod)
            {
                Profile.Mod config = new() { Id = mod.WorkshopId };
                if (!profile.Mods.Contains(config))
                    profile.Mods.Add(config);
            }
            else
                profile.AddPlugin(Id);
        }
        else
            profile.Remove(Id);
    }

    /// <summary>
    /// Invalidate any compiled assemblies on the disk
    /// </summary>
    public virtual void InvalidateCache() { }

    public IReadOnlyDictionary<string, string> GetNamedAssets() => namedAssets;

    public string GetConfigPath(string name, string extension = null)
    {
        string data = Path.Combine(ConfigManager.Instance.PulsarDir, "Data");

        if (!Directory.Exists(data))
            Directory.CreateDirectory(data);

        string config = Path.Combine(data, name);
        if (extension is null)
        {
            if (!Directory.Exists(config))
                Directory.CreateDirectory(config);
        }
        else
        {
            config += "." + extension;
        }

        return config;
    }
}
