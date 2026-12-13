using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using System.Xml.Serialization;
using FuzzySharp;
using Pulsar.Protocol.Interface;
using Pulsar.Shared.Arguments;
using Pulsar.Shared.Config;

namespace Pulsar.Shared.Data;

[XmlInclude(typeof(GitPlugin))]
[XmlInclude(typeof(ModPlugin))]
public abstract class PluginData : IEquatable<PluginData>
{
    protected IReadOnlyDictionary<string, string> namedAssets = new Dictionary<string, string>();

    public string Source;
    public abstract bool IsLocal { get; }
    public abstract bool IsCompiled { get; }

    [XmlIgnore]
    public Version Version { get; protected set; }

    [XmlIgnore]
    public virtual PluginStatus Status { get; set; } = PluginStatus.None;
    public virtual string StatusString
    {
        get
        {
            return Status switch
            {
                PluginStatus.Network => "Network!",
                PluginStatus.Environment => "Host!",
                PluginStatus.Updated => "Updated",
                PluginStatus.Error => "Error!",
                PluginStatus.Blocked => "Blocked!",
                _ => "",
            };
        }
    }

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
    public string[] DependencyIds { get; set; }

    [XmlIgnore]
    public List<PluginData> Dependencies { get; } = [];

    [XmlIgnore]
    public List<PluginData> Group { get; } = [];

    [XmlIgnore]
    public bool Enabled => ConfigManager.Instance.Profiles.Current.Contains(Id);

    internal Assembly LoadedAssembly { get; private set; }
    internal Dictionary<string, PluginData> References { get; } =
        new(StringComparer.OrdinalIgnoreCase);

    protected PluginData() { }

    /// <summary>
    /// Loads the user settings into the plugin.
    /// </summary>
    public virtual void LoadData(PluginDataConfig config) { }

    private protected void ReadDataFile(string file, Action<GitPlugin> load)
    {
        if (!File.Exists(file))
            return;

        try
        {
            XmlSerializer xml = new(typeof(PluginData));

            using StreamReader reader = File.OpenText(file);
            if (xml.Deserialize(reader) is not GitPlugin plugin)
                throw new InvalidDataException("Xml file is not of type GitHubPlugin!");

            Id = plugin.Id ?? Id;
            FriendlyName = plugin.FriendlyName;
            Tooltip = plugin.Tooltip;
            Author = plugin.Author;
            Description = plugin.Description;
            Runtimes = plugin.Runtimes ?? Runtimes;
            Platforms = plugin.Platforms ?? Platforms;
            DependencyIds = plugin.DependencyIds;

            load(plugin);
        }
        catch (Exception e)
        {
            LogFile.Error($"Error while reading the xml file {file} for {this}: {e}");
        }
    }

    public abstract Assembly GetAssembly();

    public virtual bool TryLoadAssembly(out Assembly a)
    {
        if (!IsSupportedEnvironment())
        {
            Status = PluginStatus.Environment;
            a = null;
            return false;
        }

        if (Status == PluginStatus.Error)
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

    public bool IsSupportedEnvironment()
    {
        return Tools.IsSupportedEnvironment(Runtimes, Platforms);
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
