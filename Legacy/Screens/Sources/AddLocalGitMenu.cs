using System;
using System.IO;
using System.Text;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Sandbox.Graphics.GUI;
using VRageMath;

namespace Pulsar.Legacy.Screens.Sources;

internal class AddLocalGitMenu(Action<LocalGitSource> onAdd)
    : PluginScreen(size: new Vector2(0.5f, 0.45f))
{
    private readonly Action<LocalGitSource> AddSource = onAdd;

    private MyGuiControlTextbox FileInput;
    private MyGuiControlTextbox FolderInput;
    private MyGuiControlTextbox RevisionInput;

    private MyGuiControlButton CancelButton;
    private MyGuiControlButton AddButton;

    public override string GetFriendlyName()
    {
        return typeof(AddLocalGitMenu).FullName;
    }

    public override void RecreateControls(bool constructor)
    {
        base.RecreateControls(constructor);

        MyGuiControlLabel caption = AddCaption("Git Repo (Local)", captionScale: 1.2f);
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

        MyGuiControlLabel folderLabel = new(
            position: new Vector2(0, caption.PositionY + caption.Size.Y + 1.5f * GuiSpacing),
            text: "Repository Folder",
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_TOP
        );
        FolderInput = new MyGuiControlTextbox(
            position: new Vector2(
                folderLabel.PositionX,
                folderLabel.PositionY + folderLabel.Size.Y + GuiSpacing
            )
        );
        float width = FolderInput.Size.X;
        float browseWidth = 0.3f * width;
        FolderInput.Size = new Vector2(width - browseWidth - GuiSpacing, FolderInput.Size.Y);
        FolderInput.PositionX = -0.5f * (browseWidth + GuiSpacing);
        AddButton.Enabled = false;
        FolderInput.TextChanged += box => AddButton.Enabled = Directory.Exists(box.Text);
        Controls.Add(folderLabel);
        Controls.Add(FolderInput);

        MyGuiControlButton browse = new(
            visualStyle: VRage.Game.MyGuiControlButtonStyleEnum.Rectangular,
            size: new Vector2(browseWidth, FolderInput.Size.Y / FolderInput.TextScale),
            text: new StringBuilder("Browse"),
            onButtonClick: (x) =>
                Tools.OpenFolderDialog("Open a Git repository", path => FolderInput.Text = path)
        );
        PositionToRight(FolderInput, browse, MyAlignV.Top);
        browse.Position +=
            MyGuiControlButton.GetVisualStyle(browse.VisualStyle).Padding.TopLeftOffset / 2;
        Controls.Add(browse);

        MyGuiControlLabel revisionLabel = new(
            position: new Vector2(0, FolderInput.PositionY + FolderInput.Size.Y + GuiSpacing),
            text: "Revision",
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_TOP
        );
        RevisionInput = new MyGuiControlTextbox(
            position: new Vector2(
                revisionLabel.PositionX,
                revisionLabel.PositionY + revisionLabel.Size.Y + GuiSpacing
            ),
            defaultText: "HEAD"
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
    }

    private void OnAddClick()
    {
        DirectoryInfo folder = new(FolderInput.Text);
        string revision = RevisionInput.Text;
        LocalGitSource source = new()
        {
            Name = folder.Name,
            Folder = folder.FullName,
            Revision = string.IsNullOrWhiteSpace(revision) ? "HEAD" : revision,
            File = FileInput.Text,
            Enabled = true,
        };

        AddSource(source);
        CloseScreen();
    }
}
