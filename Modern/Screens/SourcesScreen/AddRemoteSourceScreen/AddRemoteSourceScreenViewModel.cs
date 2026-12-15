using System.Linq;
using Keen.VRage.UI.Screens;
using Pulsar.Shared;
using Pulsar.Shared.Config;

namespace Pulsar.Modern.Screens.SourcesScreen.AddRemoteSourceScreen;

internal class AddRemoteSourceScreenViewModel : ScreenViewModel
{
    public enum RemoteSourceType
    {
        Hub,
        Plugin,
        Mod,
    }

    public RemoteSourceType SourceType { get; private set; }

    public string DisplayName { get; set; } = string.Empty;
    public string Repository { get; set; } = string.Empty;
    public string Revision { get; set; } = "main";
    public string MetadataFile { get; set; } = "PluginHub.xml";
    public string SteamId
    {
        get;
        set
        {
            string text = value;
            if (text.All(c => char.IsDigit(c)))
            {
                field = text;
                return;
            }

            field = string.Concat(text.Where(char.IsNumber));
        }
    } = string.Empty;

    public bool IsRequiredFieldsEmpty
    {
        get
        {
            return SourceType switch
            {
                RemoteSourceType.Hub or RemoteSourceType.Plugin => (
                    string.IsNullOrWhiteSpace(DisplayName) && SourceType == RemoteSourceType.Hub
                )
                    || Tools.GetRepoName(Repository) is null
                    || string.IsNullOrWhiteSpace(Revision)
                    || (
                        string.IsNullOrWhiteSpace(MetadataFile)
                        && SourceType == RemoteSourceType.Plugin
                    ),
                RemoteSourceType.Mod => string.IsNullOrWhiteSpace(DisplayName)
                    || string.IsNullOrWhiteSpace(SteamId),

                _ => false,
            };
        }
    }

    private readonly SourcesScreenViewModel parentVm;

    public AddRemoteSourceScreenViewModel(SourcesScreenViewModel vm, RemoteSourceType sourceType)
    {
        KeepsOtherScreensVisible = false;
        AllowsInputBelowUI = false;
        AllowsInputFromLowerScreens = false;
        InitializeInputContext();

        parentVm = vm;
        SourceType = sourceType;

        CheckClipboard();
    }

    private void CheckClipboard()
    {
        string clipboard = Tools.GetClipboard();

        if (string.IsNullOrEmpty(clipboard))
            return;

        string[] parts = null;
        switch (SourceType)
        {
            case RemoteSourceType.Hub:
                parts = clipboard.Split('/');
                if (parts.Length == 4 && parts[0] == "sehub")
                {
                    DisplayName = parts[1] + "/" + parts[2];
                    Repository = DisplayName;
                    Revision = parts[3];
                }
                break;
            case RemoteSourceType.Plugin:
                parts = clipboard.Split('/');
                if (parts.Length == 5 && parts[0] == "seplugin")
                {
                    Repository = parts[1] + "/" + parts[2];
                    Revision = parts[3];
                    MetadataFile = parts[4];
                }
                break;
            case RemoteSourceType.Mod:
                parts = clipboard.Split('/');
                if (parts.Length == 3 && parts[0] == "semod")
                {
                    DisplayName = parts[1];
                    SteamId = parts[2];
                }
                break;
        }
    }

    public bool AddSource()
    {
        if (IsRequiredFieldsEmpty)
            return false;

        switch (SourceType)
        {
            case RemoteSourceType.Hub:
                RemoteHubConfig hubSource = new()
                {
                    Name = DisplayName,
                    Repo = Repository,
                    Revision = Revision,
                    LastCheck = null,
                    Hash = null,
                    Enabled = true,
                    Trusted = false,
                };
                parentVm.AddRemoteHub(new(hubSource));
                break;
            case RemoteSourceType.Plugin:
                RemotePluginConfig pluginSource = new()
                {
                    Name = Tools.GetRepoName(Repository),
                    Repo = Repository,
                    Revision = Revision,
                    File = MetadataFile,
                    LastCheck = null,
                    Enabled = true,
                    Trusted = false,
                };
                parentVm.AddRemotePlugin(new(pluginSource));
                break;
            case RemoteSourceType.Mod:
                ModConfig source = new()
                {
                    Name = DisplayName,
                    ID = long.Parse(SteamId),
                    Enabled = true,
                };
                parentVm.AddMod(new(source));
                break;
        }

        return true;
    }
}
