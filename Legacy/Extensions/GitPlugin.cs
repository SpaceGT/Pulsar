using System;
using Pulsar.Legacy.Screens;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;
using Sandbox.Graphics.GUI;

namespace Pulsar.Legacy.Extensions;

internal static class GitPluginExtensions
{
    public static void AddDetailControls(
        this GitPlugin gitPlugin,
        PluginDetailMenu screen,
        MyGuiControlBase bottomControl,
        out MyGuiControlBase topControl
    )
    {
        if (gitPlugin.AlternateVersions is null || gitPlugin.AlternateVersions.Length == 0)
        {
            topControl = null;
            return;
        }

        var draftConfig = (GitHubPluginConfig)screen.draft.GetData(gitPlugin.Id);

        MyGuiControlCombobox versionDropdown = new();
        versionDropdown.AddItem(-1, "Default");
        int selectedKey = -1;
        for (int i = 0; i < gitPlugin.AlternateVersions.Length; i++)
        {
            GitPlugin.GitHubSource version = gitPlugin.AlternateVersions[i];
            versionDropdown.AddItem(i, version.Name);
            if (version.Name == draftConfig?.SelectedVersion)
                selectedKey = i;
        }
        versionDropdown.SelectItemByKey(selectedKey);
        versionDropdown.Enabled = draftConfig is not null;
        versionDropdown.ItemSelected += () =>
        {
            int selectedKey = (int)versionDropdown.GetSelectedKey();
            if (selectedKey >= 0)
                draftConfig.SelectedVersion = gitPlugin.AlternateVersions[selectedKey].Name;
            else
                draftConfig.SelectedVersion = null;
        };

        screen.PositionAbove(bottomControl, versionDropdown, MyAlignH.Left);
        screen.Controls.Add(versionDropdown);

        MyGuiControlLabel lblVersion = new(text: "Installed Version");
        screen.PositionAbove(versionDropdown, lblVersion, align: MyAlignH.Left, spacing: 0);
        screen.Controls.Add(lblVersion);
        topControl = lblVersion;
    }

    public static void Show(this GitPlugin gitPlugin)
    {
        if (gitPlugin.GetRepositoryLink() is not Uri url)
            return;

        if (url.IsFile)
            Tools.ShowInFileManager(url.LocalPath);
        else
            MyGuiSandbox.OpenUrl(url.AbsoluteUri, UrlOpenMode.SteamOrExternalWithConfirm);
    }
}
