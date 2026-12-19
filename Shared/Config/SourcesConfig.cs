using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace Pulsar.Shared.Config;

public class SourcesConfig
{
    private const string fileName = "sources.xml";
    private string filePath;

    public bool ShowWarning { get; set; } = true;
    public int MaxSourceAge { get; set; } = 2;

    [XmlArray]
    [XmlArrayItem("LocalHub")]
    public LocalHubSource[] LocalHubSources { get; set; } = [];

    [XmlArray]
    [XmlArrayItem("RemoteHub")]
    public RemoteHubSource[] RemoteHubSources { get; set; } = [];

    [XmlArray("RemotePluginSources")]
    [XmlArrayItem("RemotePlugin")]
    public RemoteGitSource[] RemoteGitSources { get; set; } = [];

    [XmlArray]
    [XmlArrayItem("LocalGit")]
    public LocalGitSource[] LocalGitSources { get; set; } = [];

    [XmlArray]
    [XmlArrayItem("RemotePrebuilt")]
    public RemotePrebuiltSource[] RemotePrebuiltSources { get; set; } = [];

    [XmlArray]
    [XmlArrayItem("LocalPrebuilt")]
    public LocalPrebuiltSource[] LocalPrebuiltSources { get; set; } = [];

    [XmlArray("LocalPluginSources")]
    [XmlArrayItem("LocalPlugin")]
    public FolderSource[] FolderSources { get; set; } = [];

    [XmlArray("ModSources")]
    [XmlArrayItem("Mod")]
    public WorkshopSource[] WorkshopSources { get; set; } = [];

    public List<Source> GetSources() =>
        [
            .. RemoteHubSources,
            .. LocalHubSources,
            .. RemoteGitSources,
            .. LocalGitSources,
            .. RemotePrebuiltSources,
            .. LocalPrebuiltSources,
            .. FolderSources,
            .. WorkshopSources,
        ];

    public void SetSources(List<Source> sources)
    {
        RemoteHubSources = [.. sources.OfType<RemoteHubSource>()];
        LocalHubSources = [.. sources.OfType<LocalHubSource>()];
        RemoteGitSources = [.. sources.OfType<RemoteGitSource>()];
        LocalGitSources = [.. sources.OfType<LocalGitSource>()];
        RemotePrebuiltSources = [.. sources.OfType<RemotePrebuiltSource>()];
        LocalPrebuiltSources = [.. sources.OfType<LocalPrebuiltSource>()];
        FolderSources = [.. sources.OfType<FolderSource>()];
        WorkshopSources = [.. sources.OfType<WorkshopSource>()];
    }

    public void Save()
    {
        try
        {
            LogFile.WriteLine("Saving config");
            XmlSerializer serializer = new(typeof(SourcesConfig));
            string dir = Path.GetDirectoryName(filePath);
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            if (File.Exists(filePath))
                File.Delete(filePath);
            FileStream fs = File.OpenWrite(filePath);
            serializer.Serialize(fs, this);
            fs.Flush();
            fs.Close();
        }
        catch (Exception e)
        {
            LogFile.Error($"An error occurred while saving sources config: " + e);
        }
    }

    internal static SourcesConfig Load(string mainDirectory, RemoteHubSource[] defaultHubs)
    {
        SourcesConfig config;
        string path = Path.Combine(mainDirectory, fileName);

        // Compatibility with pre-v2.5 Pulsar installs
        string source = File.Exists(path) ? path : Path.Combine(mainDirectory, "Sources", fileName);

        if (File.Exists(source))
        {
            try
            {
                XmlSerializer serializer = new(typeof(SourcesConfig));
                using (FileStream fs = File.OpenRead(source))
                    config = (SourcesConfig)serializer.Deserialize(fs);
                config.filePath = path;
                return config;
            }
            catch (Exception e)
            {
                LogFile.Error($"An error occurred while loading sources config: " + e);
            }
        }

        config = new SourcesConfig { filePath = path, RemoteHubSources = defaultHubs };

        return config;
    }
}
