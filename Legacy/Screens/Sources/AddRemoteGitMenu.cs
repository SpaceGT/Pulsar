using System;
using System.Text;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Sandbox.Graphics.GUI;
using VRageMath;

namespace Pulsar.Legacy.Screens.Sources;

internal class AddRemoteGitMenu(Action<RemotePluginConfig> onAdd)
    : PluginScreen(size: new Vector2(0.5f, 0.45f))
{
    private readonly Action<RemotePluginConfig> AddSource = onAdd;

    private MyGuiControlTextbox FileInput;
    private MyGuiControlTextbox RepoInput;
    private MyGuiControlTextbox RevisionInput;

    private MyGuiControlButton CancelButton;
    private MyGuiControlButton AddButton;

    public override string GetFriendlyName()
    {
        return typeof(AddRemoteGitMenu).FullName;
    }

    public override void RecreateControls(bool constructor)
    {
        base.RecreateControls(constructor);

        MyGuiControlLabel caption = AddCaption("Git Repo (Remote)", captionScale: 1.2f);
        AddBarBelow(caption);

        Vector2 bottomMid = new(0, m_size.Value.Y / 2);

        CancelButton = new MyGuiControlButton(
            position: new Vector2(bottomMid.X - GuiSpacing, bottomMid.Y - GuiSpacing),
            text: new StringBuilder("Cancel"),
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_RIGHT_AND_VERTICAL_BOTTOM,
            onButtonClick: (x) => CloseScreen()
        );
        AddButton = new MyGuiControlButton(
            position: new Vector2(bottomMid.X + GuiSpacing, bottomMid.Y - GuiSpacing),
            text: new StringBuilder("Add"),
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_BOTTOM,
            onButtonClick: (x) => OnAddClick()
        );

        Controls.Add(AddButton);
        Controls.Add(CancelButton);

        MyGuiControlLabel repoLabel = new(
            position: new Vector2(0, caption.PositionY + caption.Size.Y + 1.5f * GuiSpacing),
            text: "Repository",
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_TOP
        );
        RepoInput = new MyGuiControlTextbox(
            position: new Vector2(
                repoLabel.PositionX,
                repoLabel.PositionY + repoLabel.Size.Y + GuiSpacing
            )
        );
        AddButton.Enabled = false;
        RepoInput.TextChanged += box => AddButton.Enabled = Tools.GetRepoName(box.Text) is not null;
        Controls.Add(repoLabel);
        Controls.Add(RepoInput);

        MyGuiControlLabel revisionLabel = new(
            position: new Vector2(0, RepoInput.PositionY + RepoInput.Size.Y + GuiSpacing),
            text: "Revision",
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_TOP
        );
        RevisionInput = new MyGuiControlTextbox(
            position: new Vector2(
                revisionLabel.PositionX,
                revisionLabel.PositionY + revisionLabel.Size.Y + GuiSpacing
            ),
            defaultText: "main"
        );
        Controls.Add(revisionLabel);
        Controls.Add(RevisionInput);

        MyGuiControlLabel fileLabel = new(
            position: new Vector2(0, RevisionInput.PositionY + RevisionInput.Size.Y + GuiSpacing),
            text: "Metadata File",
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_TOP
        );
        FileInput = new MyGuiControlTextbox(
            position: new Vector2(
                fileLabel.PositionX,
                fileLabel.PositionY + fileLabel.Size.Y + GuiSpacing
            ),
            defaultText: "PluginHub.xml"
        );
        Controls.Add(fileLabel);
        Controls.Add(FileInput);

        string clipboard = Tools.GetClipboard();
        if (!string.IsNullOrEmpty(clipboard))
        {
            string[] parts = clipboard.Split('/');
            if (parts.Length == 5 && parts[0] == "seplugin")
            {
                RepoInput.Text = parts[1] + "/" + parts[2];
                RevisionInput.Text = parts[3];
                FileInput.Text = parts[4];
            }
        }
    }

    private void OnAddClick()
    {
        RemotePluginConfig source = new()
        {
            Name = Tools.GetRepoName(RepoInput.Text),
            Repo = RepoInput.Text,
            Revision = RevisionInput.Text,
            File = FileInput.Text,
            LastCheck = null,
            Enabled = true,
            Trusted = false,
        };

        AddSource(source);
        CloseScreen();
    }

    public override void OnRemoved()
    {
        base.OnRemoved();
    }
}
