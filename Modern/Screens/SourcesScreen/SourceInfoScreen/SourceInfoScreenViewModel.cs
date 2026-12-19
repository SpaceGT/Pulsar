using System;
using Keen.VRage.UI.Screens;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;

namespace Pulsar.Modern.Screens.SourcesScreen.SourceInfoScreen;

internal class SourceInfoScreenViewModel : ScreenViewModel
{
    public string SourceInfoText
    {
        get
        {
            if (sourceViewModel.IsHub)
                return GetHubInfoText(sourceViewModel);

            if (sourceViewModel.IsPlugin)
                return GetPluginInfoText(sourceViewModel);

            return GetModInfoText(sourceViewModel);
        }
    }

    public string SourceName => sourceViewModel.Name;

    private readonly SourceViewModel sourceViewModel;

    private readonly SourcesScreenViewModel sourceScreenVm;

    public SourceInfoScreenViewModel(SourcesScreenViewModel vm, SourceViewModel sourceVm)
    {
        KeepsOtherScreensVisible = false;
        AllowsInputBelowUI = false;
        AllowsInputFromLowerScreens = false;

        sourceViewModel = sourceVm;
        sourceScreenVm = vm;

        InitializeInputContext();
    }

    public void RemoveSource()
    {
        sourceScreenVm.ModifySource(sourceViewModel, false, true);
    }

    private string GetHubInfoText(SourceViewModel hubVm)
    {
        string hubInfoText = string.Empty;

        hubInfoText += $"Name: {hubVm.Name}\n";

        if (hubVm.Config is RemoteHubSource remoteCfg)
        {
            hubInfoText += "Type: Hub (Remote)\n";
            hubInfoText += $"Repository: {remoteCfg.Repo}\n";
            hubInfoText += $"Revision: {remoteCfg.Revision}\n";
            hubInfoText += $"Last Check: {DateToString(remoteCfg.LastCheck)}\n";
            hubInfoText += $"Commit: {remoteCfg.Hash ?? "Unknown"}\n";
        }
        else if (hubVm.Config is LocalHubSource localCfg)
        {
            hubInfoText += "Type: Hub (Local)\n";
            hubInfoText += $"Folder: {localCfg.Folder}\n";
            hubInfoText += $"Content Hash: {localCfg.Hash ?? "Unknown"}\n";
        }

        hubInfoText += $"Enabled: {hubVm.IsEnabled}\n";

        if (hubVm.Config is RemoteHubSource remoteHub)
            hubInfoText += $"Trusted: {remoteHub.Trusted}\n";

        return hubInfoText;
    }

    private string GetPluginInfoText(SourceViewModel pluginVm)
    {
        string pluginInfoText = string.Empty;

        pluginInfoText += $"Name: {pluginVm.Name}\n";

        if (pluginVm.Config is RemoteGitSource remoteCfg)
        {
            pluginInfoText += "Type: Git Repo (Remote)\n";
            pluginInfoText += $"Repository: {remoteCfg.Repo}\n";
            pluginInfoText += $"Revision: {remoteCfg.Revision}\n";
            pluginInfoText += $"Metadata File: {remoteCfg.File}\n";
            pluginInfoText += $"Commit: {remoteCfg.Hash ?? "Unknown"}\n";
            pluginInfoText += $"Last Check: {DateToString(remoteCfg.LastCheck)}\n";
        }
        else if (pluginVm.Config is LocalGitSource localGit)
        {
            pluginInfoText += "Type: Git Repo (Local)\n";
            pluginInfoText += $"Repository: {localGit.Folder}\n";
            pluginInfoText += $"Revision: {localGit.Revision}\n";
            string file = string.IsNullOrEmpty(localGit.File) ? "None" : localGit.File;
            pluginInfoText += $"Metadata File: {file}\n";
            pluginInfoText += $"Commit: {localGit.Hash ?? "Unknown"}\n";
        }
        else if (pluginVm.Config is RemotePrebuiltSource remotePrebuilt)
        {
            DateTime? lastCheck = PrebuiltPlugin.GetLastCheck(remotePrebuilt.Url);
            pluginInfoText += "Type: Prebuilt (Remote)\n";
            pluginInfoText += $"Download URL: {remotePrebuilt.Url}\n";
            pluginInfoText += $"SHA-256: {remotePrebuilt.Sha256 ?? "None"}\n";
            pluginInfoText += $"Last Check: {DateToString(lastCheck)}\n";
        }
        else if (pluginVm.Config is LocalPrebuiltSource prebuilt)
        {
            pluginInfoText += "Type: Prebuilt (Local)\n";
            pluginInfoText += $"File: {prebuilt.File}\n";
        }
        else if (pluginVm.Config is FolderSource localCfg)
        {
            pluginInfoText += "Type: Folder (Local)\n";
            pluginInfoText += $"Folder: {localCfg.Folder}\n";
            string file = string.IsNullOrEmpty(localCfg.File) ? "None" : localCfg.File;
            pluginInfoText += $"Metadata File: {file}\n";
        }

        pluginInfoText += $"Enabled: {pluginVm.IsEnabled}\n";

        if (pluginVm.Config is RemoteGitSource or RemotePrebuiltSource)
            pluginInfoText += $"Trusted: {pluginVm.IsTrusted}\n";

        return pluginInfoText;
    }

    private string GetModInfoText(SourceViewModel modVm)
    {
        string modInfoText = string.Empty;

        modInfoText += "Type: Workshop Mod\n";
        modInfoText += $"Name: {modVm.Name}\n";
        modInfoText += $"Workshop ID: {modVm.WorkshopId}\n";
        modInfoText += $"Enabled: {modVm.IsEnabled}\n";

        return modInfoText;
    }

    private string DateToString(DateTime? dateTime)
    {
        if (dateTime is DateTime dt)
            return dt.ToLocalTime().ToString("HH:mm:ss yyyy-MM-dd");

        return "Never";
    }
}
