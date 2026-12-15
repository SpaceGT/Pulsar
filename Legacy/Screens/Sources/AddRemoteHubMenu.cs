using System;
using System.Text;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Sandbox.Graphics.GUI;
using VRageMath;

namespace Pulsar.Legacy.Screens.Sources;

internal class AddRemoteHubMenu(Action<RemoteHubConfig> onAdd)
    : PluginScreen(size: new Vector2(0.5f, 0.45f))
{
    private readonly Action<RemoteHubConfig> AddSource = onAdd;

    private MyGuiControlTextbox NameInput;
    private MyGuiControlTextbox RepoInput;
    private MyGuiControlTextbox RevisionInput;

    private MyGuiControlButton CancelButton;
    private MyGuiControlButton AddButton;

    public override string GetFriendlyName()
    {
        return typeof(AddRemoteHubMenu).FullName;
    }

    public override void RecreateControls(bool constructor)
    {
        base.RecreateControls(constructor);

        MyGuiControlLabel caption = AddCaption("Hub (Remote)", captionScale: 1.2f);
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

        MyGuiControlLabel nameLabel = new(
            position: new Vector2(0, caption.PositionY + caption.Size.Y + 1.5f * GuiSpacing),
            text: "Name",
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_TOP
        );
        NameInput = new MyGuiControlTextbox(
            position: new Vector2(
                nameLabel.PositionX,
                nameLabel.PositionY + nameLabel.Size.Y + GuiSpacing
            )
        );
        Controls.Add(nameLabel);
        Controls.Add(NameInput);

        MyGuiControlLabel repoLabel = new(
            position: new Vector2(0, NameInput.PositionY + NameInput.Size.Y + GuiSpacing),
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

        string clipboard = Tools.GetClipboard();
        if (!string.IsNullOrEmpty(clipboard))
        {
            string[] parts = clipboard.Split('/');
            if (parts.Length == 4 && parts[0] == "sehub")
            {
                NameInput.Text = parts[1] + "/" + parts[2];
                RepoInput.Text = NameInput.Text;
                RevisionInput.Text = parts[3];
            }
        }
    }

    private void OnAddClick()
    {
        RemoteHubConfig source = new()
        {
            Name = NameInput.Text,
            Repo = RepoInput.Text,
            Revision = RevisionInput.Text,
            LastCheck = null,
            Hash = null,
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
