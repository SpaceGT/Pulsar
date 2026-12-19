using System;
using System.Text;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;
using Sandbox.Graphics.GUI;
using VRageMath;
using static Sandbox.Graphics.GUI.MyGuiControlTable;

namespace Pulsar.Legacy.Screens.Sources;

internal class ViewSourceMenu(Source source, Action<Source> onRemove, bool enabled)
    : PluginScreen(size: new Vector2(0.75f, 0.5f))
{
    private MyGuiControlButton CloseButton;
    private MyGuiControlButton RemoveButton;

    public override string GetFriendlyName()
    {
        return typeof(ViewSourceMenu).FullName;
    }

    public override void RecreateControls(bool constructor)
    {
        base.RecreateControls(constructor);

        MyGuiControlLabel caption = AddCaption("Source Info", captionScale: 1.2f);
        AddBarBelow(caption);

        Vector2 bottomMid = new(0, m_size.Value.Y / 2);

        CloseButton = new MyGuiControlButton(
            position: new Vector2(bottomMid.X - GuiSpacing, bottomMid.Y - GuiSpacing),
            text: new StringBuilder("Back"),
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_RIGHT_AND_VERTICAL_BOTTOM,
            onButtonClick: (x) => CloseScreen()
        );
        RemoveButton = new MyGuiControlButton(
            position: new Vector2(bottomMid.X + GuiSpacing, bottomMid.Y - GuiSpacing),
            text: new StringBuilder("Remove"),
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_BOTTOM,
            onButtonClick: (x) => PromptRemoveSource()
        );

        Controls.Add(RemoveButton);
        Controls.Add(CloseButton);

        MyGuiControlTable list = CreateSourceTable(
            size: new Vector2(
                m_size.Value.X - GuiSpacing * 2,
                m_size.Value.Y - (caption.Size.Y + CloseButton.Size.Y + GuiSpacing)
            ),
            position: new Vector2(0, 0.5f * m_size.Value.Y - (CloseButton.Size.Y + GuiSpacing * 2)),
            bottomPadding: CloseButton.Size.Y + GuiSpacing * 2
        );

        Controls.Add(list);
    }

    private MyGuiControlTable CreateSourceTable(Vector2 size, Vector2 position, float bottomPadding)
    {
        MyGuiControlTable list = new()
        {
            Position = position,
            Size = new Vector2(size.X, 0), // VisibleRowsCount controls y size
            OriginAlign = VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_BOTTOM,
        };

        SetTableHeight(list, size.Y - bottomPadding);

        list.ColumnsCount = 2;
        list.HeaderVisible = false;
        list.BorderHighlightEnabled = false;
        list.SetCustomColumnWidths([0.27f, 0.73f]);
        list.SetColumnComparison(0, CellTextComparison);
        list.SortByColumn(0, SortStateEnum.Ascending, true);

        PopulateList(list);
        return list;
    }

    private int CellTextComparison(Cell x, Cell y)
    {
        return TextComparison(x.Text, y.Text);
    }

    private static int TextComparison(StringBuilder x, StringBuilder y)
    {
        if (x is null)
        {
            if (y is null)
                return 0;
            return 1;
        }

        if (y is null)
            return -1;

        return x.CompareTo(y);
    }

    private void RemoteHubList(MyGuiControlTable list, RemoteHubSource remoteHub)
    {
        AddRow(list, "Type", "Hub (Remote)");
        AddRow(list, "Name", remoteHub.Name);
        AddRow(list, "Repository", remoteHub.Repo);
        AddRow(list, "Revision", remoteHub.Revision);
        AddRow(list, "Last Check", DateToString(remoteHub.LastCheck));
        AddRow(list, "Commit", remoteHub.Hash ?? "Unknown");
        AddRow(list, "Enabled", enabled.ToString());
        AddRow(list, "Trusted", remoteHub.Trusted.ToString());
    }

    private void LocalHubList(MyGuiControlTable list, LocalHubSource localHub)
    {
        AddRow(list, "Type", "Hub (Local)");
        AddRow(list, "Name", localHub.Name);
        AddRow(list, "Folder", localHub.Folder);
        AddRow(list, "Content Hash", localHub.Hash ?? "Unknown");
        AddRow(list, "Enabled", enabled.ToString());
    }

    private void RemotePluginList(MyGuiControlTable list, RemoteGitSource remotePlugin)
    {
        AddRow(list, "Type", "Git Repo (Remote)");
        AddRow(list, "Name", remotePlugin.Name);
        AddRow(list, "Repository", remotePlugin.Repo);
        AddRow(list, "Revision", remotePlugin.Revision);
        AddRow(list, "Metadata File", remotePlugin.File);
        AddRow(list, "Commit", remotePlugin.Hash ?? "Unknown");
        AddRow(list, "Last Check", DateToString(remotePlugin.LastCheck));
        AddRow(list, "Enabled", enabled.ToString());
        AddRow(list, "Trusted", remotePlugin.Trusted.ToString());
    }

    private void LocalGitList(MyGuiControlTable list, LocalGitSource localGit)
    {
        AddRow(list, "Type", "Git Repo (Local)");
        AddRow(list, "Name", localGit.Name);
        AddRow(list, "Repository", localGit.Folder);
        AddRow(list, "Revision", localGit.Revision);
        AddRow(list, "Metadata File", string.IsNullOrEmpty(localGit.File) ? "None" : localGit.File);
        AddRow(list, "Commit", localGit.Hash ?? "Unknown");
        AddRow(list, "Enabled", enabled.ToString());
    }

    private void RemotePrebuiltList(MyGuiControlTable list, RemotePrebuiltSource plugin)
    {
        AddRow(list, "Type", "Prebuilt (Remote)");
        AddRow(list, "Name", plugin.Name);
        AddRow(list, "Download URL", plugin.Url);
        AddRow(list, "SHA-256", plugin.Sha256 ?? "None");
        AddRow(list, "Last Check", DateToString(PrebuiltPlugin.GetLastCheck(plugin.Url)));
        AddRow(list, "Enabled", enabled.ToString());
        AddRow(list, "Trusted", plugin.Trusted.ToString());
    }

    private void LocalPrebuiltList(MyGuiControlTable list, LocalPrebuiltSource plugin)
    {
        AddRow(list, "Type", "Prebuilt (Local)");
        AddRow(list, "Name", plugin.Name);
        AddRow(list, "File", plugin.File);
        AddRow(list, "Enabled", enabled.ToString());
    }

    private void LocalPluginList(MyGuiControlTable list, FolderSource localPlugin)
    {
        AddRow(list, "Type", "Folder (Local)");
        AddRow(list, "Name", localPlugin.Name);
        AddRow(list, "Folder", localPlugin.Folder);
        AddRow(
            list,
            "Metadata File",
            string.IsNullOrEmpty(localPlugin.File) ? "None" : localPlugin.File
        );
        AddRow(list, "Enabled", enabled.ToString());
    }

    private void ModList(MyGuiControlTable list, WorkshopSource mod)
    {
        AddRow(list, "Type", "Workshop Mod");
        AddRow(list, "Name", mod.Name);
        AddRow(list, "Workshop ID", mod.ID.ToString());
        AddRow(list, "Enabled", enabled.ToString());
    }

    private string DateToString(DateTime? dateTime)
    {
        if (dateTime is DateTime dt)
            return dt.ToLocalTime().ToString("HH:mm:ss yyyy-MM-dd");

        return "Never";
    }

    private void PopulateList(MyGuiControlTable list)
    {
        list.Clear();
        list.Controls.Clear();

        if (source is RemoteHubSource remoteHub)
            RemoteHubList(list, remoteHub);
        else if (source is LocalHubSource localHub)
            LocalHubList(list, localHub);
        else if (source is RemoteGitSource remotePlugin)
            RemotePluginList(list, remotePlugin);
        else if (source is LocalGitSource localGit)
            LocalGitList(list, localGit);
        else if (source is RemotePrebuiltSource remotePrebuilt)
            RemotePrebuiltList(list, remotePrebuilt);
        else if (source is LocalPrebuiltSource prebuilt)
            LocalPrebuiltList(list, prebuilt);
        else if (source is FolderSource localPlugin)
            LocalPluginList(list, localPlugin);
        else if (source is WorkshopSource mod)
            ModList(list, mod);
    }

    private void PromptRemoveSource()
    {
        var msgBox = MyGuiSandbox.CreateMessageBox(
            messageCaption: new StringBuilder("Remove Source?"),
            messageText: new StringBuilder(
                $"Are you sure you want to remove {source.Name} from the list?"
            ),
            buttonType: MyMessageBoxButtonsType.YES_NO,
            callback: (x) =>
            {
                if (x == MyGuiScreenMessageBox.ResultEnum.YES)
                {
                    CloseScreenNow();
                    onRemove(source);
                }
            }
        );

        MyGuiSandbox.AddScreen(msgBox);
    }

    private void AddRow(MyGuiControlTable list, string name, string value)
    {
        var row = new Row();
        row.AddCell(new Cell(name));
        row.AddCell(new Cell(value, toolTip: value));
        list.Add(row);
    }

    public override void OnRemoved()
    {
        base.OnRemoved();
    }
}
