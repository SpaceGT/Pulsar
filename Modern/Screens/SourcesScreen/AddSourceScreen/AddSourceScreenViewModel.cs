using System;
using System.IO;
using Keen.Game2.Client.UI.Library.Dialogs.OneOptionDialog;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.UI.Screens;
using Keen.VRage.UI.Shared.ViewModels;
using Keen.Game2.Client.UI.Library;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Screens.SourcesScreen.AddSourceScreen;

internal class AddSourceScreenViewModel : ScreenViewModel
{
    public enum SourceType
    {
        Hub,
        RemoteGit,
        LocalGit,
        RemotePrebuilt,
        Mod,
    }

    public SourceType Type { get; private set; }

    public string Title =>
        Type switch
        {
            SourceType.Hub => "Hub (Remote)",
            SourceType.RemoteGit => "Git Repo (Remote)",
            SourceType.LocalGit => "Git Repo (Local)",
            SourceType.RemotePrebuilt => "Prebuilt (Remote)",
            SourceType.Mod => "Workshop Mod",
            _ => string.Empty,
        };

    public string DisplayName { get; set; } = string.Empty;
    public string Repository { get; set; } = string.Empty;
    public string Revision { get; set; } = "main";
    public string MetadataFile { get; set; } = "PluginHub.xml";
    public string Url { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public string SteamId { get; set; } = string.Empty;

    private bool IsRequiredFieldsEmpty
    {
        get
        {
            return Type switch
            {
                SourceType.Hub or SourceType.RemoteGit => (
                    string.IsNullOrWhiteSpace(DisplayName) && Type == SourceType.Hub
                )
                    || Tools.GetRepoName(Repository) is null
                    || string.IsNullOrWhiteSpace(Revision)
                    || (string.IsNullOrWhiteSpace(MetadataFile) && Type == SourceType.RemoteGit),
                SourceType.LocalGit => !Directory.Exists(Repository),
                SourceType.RemotePrebuilt => string.IsNullOrWhiteSpace(Url),
                SourceType.Mod => string.IsNullOrWhiteSpace(DisplayName)
                    || !ulong.TryParse(SteamId, out ulong id)
                    || id == 0,

                _ => false,
            };
        }
    }

    private readonly SourcesScreenViewModel parentVm;
    [Service]
    private readonly SharedUIComponent _sharedUI;

    public AddSourceScreenViewModel(
        SourcesScreenViewModel vm,
        SourceType sourceType,
        IViewModelFactory factory
    )
        : base(factory)
    {
        KeepsOtherScreensVisible = false;
        AllowsInputBelowUI = false;
        AllowsInputFromLowerScreens = false;
        InitializeInputContext();

        parentVm = vm;
        Type = sourceType;

        if (sourceType == SourceType.LocalGit)
            Revision = "HEAD";
    }

    public void Cancel() => SignalWantsClose();

    public void ConfirmAdd()
    {
        if (!AddSource())
            ShowMissingRequiredInfoDialog();
        else
            SignalWantsClose();
    }

    public bool AddSource()
    {
        if (IsRequiredFieldsEmpty)
            return false;

        switch (Type)
        {
            case SourceType.Hub:
                RemoteHubSource hubSource = new()
                {
                    Name = DisplayName,
                    Repo = Repository,
                    Revision = Revision,
                    LastCheck = null,
                    Hash = null,
                    Enabled = true,
                    Trusted = false,
                };
                parentVm.AddRemoteHub(hubSource);
                break;
            case SourceType.RemoteGit:
                RemoteGitSource pluginSource = new()
                {
                    Name = Tools.GetRepoName(Repository),
                    Repo = Repository,
                    Revision = Revision,
                    File = MetadataFile,
                    LastCheck = null,
                    Enabled = true,
                    Trusted = false,
                };
                parentVm.AddRemoteGit(pluginSource);
                break;
            case SourceType.LocalGit:
                DirectoryInfo folder = new(Repository);
                LocalGitSource localSource = new()
                {
                    Name = folder.Name,
                    Folder = folder.FullName,
                    Revision = string.IsNullOrWhiteSpace(Revision) ? "HEAD" : Revision,
                    File = MetadataFile,
                    Enabled = true,
                };
                parentVm.AddLocalGit(localSource);
                break;
            case SourceType.RemotePrebuilt:
                string sha256 = string.IsNullOrWhiteSpace(Sha256) ? null : Sha256.Trim();
                Uri uri = PrebuiltPlugin.Validate(Url.Trim(), sha256);
                RemotePrebuiltSource prebuilt = new()
                {
                    Name = Path.GetFileName(uri.LocalPath),
                    Url = uri.AbsoluteUri,
                    Sha256 = sha256,
                    Enabled = true,
                };
                parentVm.AddRemotePrebuilt(prebuilt);
                break;
            case SourceType.Mod:
                WorkshopSource source = new()
                {
                    Name = DisplayName,
                    ID = ulong.Parse(SteamId),
                    Enabled = true,
                };
                parentVm.AddMod(source);
                break;
        }

        return true;
    }

    public void ShowMissingRequiredInfoDialog()
    {
        var definition = ScreenTools.GetDefaultOkDialog();
        definition.Title = ScreenTools.GetKeyFromString("Missing Required Info");
        definition.Content = ScreenTools.GetKeyFromString(
            "There is missing info that is required to add this source.\n"
                + "Please add all required infomation."
        );
        definition.ConfirmOption = ScreenTools.GetKeyFromString("Ok");

        _sharedUI.ShowDialog(new OneOptionDialogViewModel(definition));
    }
}

