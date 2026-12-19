using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Pulsar.Protocol.Interface;
using Pulsar.Shared;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;
using Sandbox;
using Sandbox.Graphics.GUI;
using VRage.Audio;
using VRageMath;

namespace Pulsar.Legacy.Screens.Sources;

internal class SourcesMenu(SourcesConfig sources) : PluginScreen(size: new Vector2(1, 0.9f))
{
    private MyGuiControlParent hubsPanel;
    private MyGuiControlParent pluginsPanel;
    private MyGuiControlParent modsPanel;

    private readonly SourcesConfig SourcesConfig = sources;
    private readonly List<Source> Sources = sources.GetSources();
    private readonly Dictionary<Source, bool> EnabledSourceChanges = [];

    private enum PluginType
    {
        Hub,
        Plugin,
        Mod,
    }

    public override string GetFriendlyName()
    {
        return typeof(SourcesMenu).FullName;
    }

    public override void RecreateControls(bool constructor)
    {
        base.RecreateControls(constructor);
        PluginList list = ConfigManager.Instance.List;

        // Top
        MyGuiControlLabel caption = AddCaption("Sources", captionScale: 1);
        AddBarBelow(caption);

        // Bottom
        Vector2 bottomMid = new(0, m_size.Value.Y / 2);
        MyGuiControlButton btnRefresh = new(
            position: new Vector2(bottomMid.X, bottomMid.Y - GuiSpacing),
            text: new StringBuilder("Refresh"),
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_BOTTOM,
            onButtonClick: (x) =>
            {
                list.RefreshSources();
                SourcesConfig.Save();
                RefreshSourcesLists();
            }
        );
        MyGuiControlButton btnApply = new(
            position: new Vector2(
                bottomMid.X - 0.5f * btnRefresh.Size.X - GuiSpacing,
                bottomMid.Y - GuiSpacing
            ),
            text: new StringBuilder("Apply"),
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_RIGHT_AND_VERTICAL_BOTTOM,
            onButtonClick: (x) =>
            {
                ApplyChanges();
                CloseScreen();
            }
        );
        MyGuiControlButton btnCancel = new(
            position: new Vector2(
                bottomMid.X + 0.5f * btnRefresh.Size.X + GuiSpacing,
                bottomMid.Y - GuiSpacing
            ),
            text: new StringBuilder("Cancel"),
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_BOTTOM,
            onButtonClick: (x) => CloseScreen()
        );
        Controls.Add(btnApply);
        Controls.Add(btnRefresh);
        Controls.Add(btnCancel);
        AddBarAbove(btnApply);

        MyLayoutTable grid = GetLayoutTableBetween(
            caption,
            btnApply,
            verticalSpacing: GuiSpacing * 2
        );
        grid.SetColumnWidthsNormalized(0.3f, 0.3f, 0.3f);
        grid.SetRowHeightsNormalized(0.05f, 0.95f);

        // Column 1
        grid.Add(new MyGuiControlLabel(text: "Hubs"), MyAlignH.Center, MyAlignV.Bottom, 0, 0);
        hubsPanel = new MyGuiControlParent();
        grid.AddWithSize(hubsPanel, MyAlignH.Center, MyAlignV.Center, 1, 0);
        CreateSourcesPanel(hubsPanel, PluginType.Hub);

        // Column 2
        grid.Add(new MyGuiControlLabel(text: "Plugins"), MyAlignH.Center, MyAlignV.Bottom, 0, 1);
        pluginsPanel = new MyGuiControlParent();
        grid.AddWithSize(pluginsPanel, MyAlignH.Center, MyAlignV.Center, 1, 1);
        CreateSourcesPanel(pluginsPanel, PluginType.Plugin);

        // Column 2
        grid.Add(new MyGuiControlLabel(text: "Mods"), MyAlignH.Center, MyAlignV.Bottom, 0, 2);
        modsPanel = new MyGuiControlParent();
        grid.AddWithSize(modsPanel, MyAlignH.Center, MyAlignV.Center, 1, 2);
        CreateSourcesPanel(modsPanel, PluginType.Mod);
    }

    private void OpenSourceView(object data)
    {
        if (data is not Source source)
            return;

        ViewSourceMenu view = new(source, RemoveSource, IsEnabled(source));
        MyGuiSandbox.AddScreen(view);
    }

    private void CreateSourcesPanel(MyGuiControlParent parent, PluginType type)
    {
        const float ButtonSpacing = 0.5f * GuiSpacing;

        Vector2 topLeft = parent.Size * -0.5f;
        MyGuiControlButton add = new(
            visualStyle: VRage.Game.MyGuiControlButtonStyleEnum.SquareSmall,
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_RIGHT_AND_VERTICAL_TOP
        );
        MyGuiControlTable list = CreateSourceTable(parent.Size, add.Size.Y, type);
        list.ItemDoubleClicked += (x, _) => OpenSourceView(x.SelectedRow.UserData);
        parent.Controls.Add(list);

        add.Position = new Vector2(-topLeft.X, topLeft.Y + list.Size.Y + ButtonSpacing);
        AddImageToButton(add, @"Textures\GUI\Icons\HUD 2017\HealthIcon.png", 0.9f);
        parent.Controls.Add(add);

        if (type == PluginType.Mod)
        {
            add.SetToolTip("Add Workshop Mod");
            add.ButtonClicked += _ => MyGuiSandbox.AddScreen(new AddWorkshopModMenu(AddMod));
            return;
        }

        MyGuiControlCombobox dropdown = new(
            position: new Vector2(add.PositionX - add.Size.X - ButtonSpacing, add.PositionY),
            size: new Vector2(parent.Size.X - add.Size.X - ButtonSpacing, add.Size.Y),
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_RIGHT_AND_VERTICAL_TOP
        );

        if (type == PluginType.Hub)
        {
            dropdown.AddItem(0, "Hub (Remote)");
            dropdown.AddItem(1, "Hub (Local)");
            add.ButtonClicked += btn =>
            {
                if (dropdown.GetSelectedKey() == 0)
                    MyGuiSandbox.AddScreen(new AddRemoteHubMenu(AddRemoteHub));
                else
                    AddLocalHub(btn);
            };
        }
        else
        {
            dropdown.AddItem(0, "Git Repo (Remote)");
            dropdown.AddItem(1, "Git Repo (Local)");
            dropdown.AddItem(2, "Prebuilt (Remote)");
            dropdown.AddItem(3, "Prebuilt (Local)");
            dropdown.AddItem(4, "Folder (Local)");
            add.ButtonClicked += btn =>
            {
                switch (dropdown.GetSelectedKey())
                {
                    case 0:
                        MyGuiSandbox.AddScreen(new AddRemoteGitMenu(AddRemoteGit));
                        break;
                    case 1:
                        MyGuiSandbox.AddScreen(new AddLocalGitMenu(AddLocalGit));
                        break;
                    case 2:
                        MyGuiSandbox.AddScreen(new AddRemotePrebuiltMenu(AddRemotePrebuilt));
                        break;
                    case 3:
                        AddLocalFile(btn);
                        break;
                    case 4:
                        AddDevelopmentFolder(btn);
                        break;
                }
            };
        }

        dropdown.ItemSelected += () => add.SetToolTip("Add " + dropdown.GetSelectedValue());
        dropdown.SelectItemByKey(0);
        parent.Controls.Add(dropdown);
    }

    private void ApplyChanges()
    {
        PluginList list = ConfigManager.Instance.List;

        SourcesConfig.SetSources(Sources);
        foreach (var change in EnabledSourceChanges)
            change.Key.Enabled = change.Value;

        list.UpdateRemoteList();
        list.UpdateLocalList();
        SourcesConfig.Save();
    }

    private void RemoveSource(Source source)
    {
        Sources.Remove(source);
        RefreshSourcesLists();
    }

    private bool IsEnabled(Source source) =>
        EnabledSourceChanges.TryGetValue(source, out bool enabled) ? enabled : source.Enabled;

    private MyGuiControlTable CreateSourceTable(
        Vector2 parentSize,
        float bottomPadding,
        PluginType type
    )
    {
        MyGuiControlTable list = new()
        {
            Position = parentSize * -0.5f, // Top left
            Size = new Vector2(parentSize.X, 0), // VisibleRowsCount controls y size
            OriginAlign = VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_TOP,
        };

        SetTableHeight(list, parentSize.Y - bottomPadding);

        if (type == PluginType.Mod)
        {
            list.ColumnsCount = 2;
            list.SetCustomColumnWidths([0.9f, 0.1f]);
            list.SetColumnName(0, new StringBuilder("Name"));
        }
        else
        {
            list.ColumnsCount = 3;
            list.SetCustomColumnWidths([0.45f, 0.45f, 0.1f]);
            list.SetColumnName(0, new StringBuilder("Name"));
            list.SetColumnName(1, new StringBuilder("Last Check"));
        }

        list.SetColumnComparison(0, CellTextComparison);
        list.SortByColumn(0, MyGuiControlTable.SortStateEnum.Ascending, true);
        PopulateList(list, type);
        return list;
    }

    private void RefreshSourcesLists()
    {
        hubsPanel.Controls.Clear();
        CreateSourcesPanel(hubsPanel, PluginType.Hub);
        pluginsPanel.Controls.Clear();
        CreateSourcesPanel(pluginsPanel, PluginType.Plugin);
        modsPanel.Controls.Clear();
        CreateSourcesPanel(modsPanel, PluginType.Mod);
    }

    private int CellTextComparison(MyGuiControlTable.Cell x, MyGuiControlTable.Cell y)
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

    private void AddSourceRow(
        MyGuiControlTable list,
        Source source,
        string lastCheck = null,
        bool trusted = false
    )
    {
        var row = new MyGuiControlTable.Row(source);

        MyGuiHighlightTexture? icon = null;
        if (trusted)
            icon = new MyGuiHighlightTexture
            {
                Normal = @"Textures\GUI\Icons\buttons\ModModioIcon.dds",
                Highlight = @"Textures\GUI\Icons\buttons\ModModioIcon.dds",
                Focus = @"Textures\GUI\Icons\buttons\ModModioIcon.dds",
                Active = @"Textures\GUI\Icons\buttons\ModModioIcon.dds",
                SizePx = new Vector2(40f, 40f),
            };

        var nameCell = new MyGuiControlTable.Cell(
            source.Name,
            iconOriginAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_CENTER,
            icon: icon
        );
        row.AddCell(nameCell);

        if (lastCheck is not null)
            row.AddCell(new MyGuiControlTable.Cell(lastCheck));

        bool enabled = IsEnabled(source);
        var enabledCell = new MyGuiControlTable.Cell(enabled.ToString());
        var enabledCheckbox = new MyGuiControlCheckbox(isChecked: enabled)
        {
            UserData = source,
            Visible = true,
        };
        enabledCheckbox.IsCheckedChanged += box => EnabledSourceChanges[source] = box.IsChecked;
        enabledCell.Control = enabledCheckbox;
        list.Controls.Add(enabledCheckbox);
        row.AddCell(enabledCell);
        list.Add(row);
    }

    private void PopulateList(MyGuiControlTable list, PluginType type)
    {
        list.Clear();
        list.Controls.Clear();

        if (type == PluginType.Hub)
        {
            foreach (RemoteHubSource source in Sources.OfType<RemoteHubSource>())
                AddSourceRow(list, source, Tools.DateToString(source.LastCheck), source.Trusted);

            foreach (LocalHubSource source in Sources.OfType<LocalHubSource>())
                AddSourceRow(list, source, "-");
        }
        else if (type == PluginType.Plugin)
        {
            foreach (RemoteGitSource source in Sources.OfType<RemoteGitSource>())
                AddSourceRow(list, source, Tools.DateToString(source.LastCheck), source.Trusted);

            foreach (LocalGitSource source in Sources.OfType<LocalGitSource>())
                AddSourceRow(list, source, "-");

            foreach (RemotePrebuiltSource source in Sources.OfType<RemotePrebuiltSource>())
            {
                string lastCheck = Tools.DateToString(PrebuiltPlugin.GetLastCheck(source.Url));
                AddSourceRow(list, source, lastCheck, source.Trusted);
            }

            foreach (LocalPrebuiltSource source in Sources.OfType<LocalPrebuiltSource>())
                AddSourceRow(list, source, "-");

            foreach (FolderSource source in Sources.OfType<FolderSource>())
                AddSourceRow(list, source, "-");
        }
        else if (type == PluginType.Mod)
            foreach (WorkshopSource source in Sources.OfType<WorkshopSource>())
                AddSourceRow(list, source);

        if (list.RowsCount == 0)
        {
            var row = new MyGuiControlTable.Row();
            string helpText = "Add sources with the buttons below";
            row.AddCell(new MyGuiControlTable.Cell(text: helpText, toolTip: helpText));
            list.Add(row);
            for (int i = 1; i < list.ColumnsCount; i++)
                list.SetColumnVisibility(i, false);
        }
        else
        {
            for (int i = 1; i < list.ColumnsCount; i++)
                list.SetColumnVisibility(i, true);
        }
    }

    private void AddLocalHub(MyGuiControlButton btn)
    {
        MyGuiSoundManager.PlaySound(GuiSounds.MouseClick);
        Tools.OpenFolderDialog(
            "Open a local plugin hub folder",
            (folder) =>
            {
                folder = Path.GetFullPath(folder);
                bool exists = Sources
                    .OfType<LocalHubSource>()
                    .Any(p => Tools.PathsEqual(p.Folder, folder));
                if (exists)
                {
                    MyGuiSandbox.AddScreen(
                        MyGuiSandbox.CreateMessageBox(
                            MyMessageBoxStyleEnum.Error,
                            messageText: new StringBuilder("That local hub already exists!"),
                            messageCaption: new StringBuilder("Pulsar")
                        )
                    );
                    return;
                }

                LocalHubSource hub = new()
                {
                    Name = new DirectoryInfo(folder).Name,
                    Folder = folder,
                    Enabled = true,
                };
                Sources.Add(hub);
                RefreshSourcesLists();
            }
        );
    }

    private void AddDevelopmentFolder(MyGuiControlButton btn)
    {
        MyGuiSoundManager.PlaySound(GuiSounds.MouseClick);
        Tools.OpenFolderDialog("Open a development folder", PromptDevelopmentFolderFile);
    }

    private void PromptDevelopmentFolderFile(string folder)
    {
        folder = Path.GetFullPath(folder);

        if (Sources.OfType<FolderSource>().Any(source => Tools.PathsEqual(source.Folder, folder)))
        {
            MyGuiSandbox.AddScreen(
                MyGuiSandbox.CreateMessageBox(
                    MyMessageBoxStyleEnum.Error,
                    messageText: new StringBuilder("That development folder already exists!"),
                    messageCaption: new StringBuilder("Pulsar")
                )
            );
            return;
        }

        MyGuiScreenMessageBox dialog = MyGuiSandbox.CreateMessageBox(
            styleEnum: MyMessageBoxStyleEnum.Info,
            buttonType: MyMessageBoxButtonsType.YES_NO,
            messageCaption: new StringBuilder("Pulsar"),
            messageText: new StringBuilder("Select a plugin data file?"),
            callback: result =>
            {
                if (result == MyGuiScreenMessageBox.ResultEnum.YES)
                    OpenDevelopmentFolderFile(folder);
                else
                    AddDevelopmentFolder(folder);
            }
        );
        MyGuiSandbox.AddScreen(dialog);
    }

    private void OpenDevelopmentFolderFile(string folder)
    {
        Tools.OpenFileDialog(
            "Open a plugin data file",
            folder,
            [new FilePickerFilter { Name = "XML files (*.xml)", Patterns = ["*.xml"] }],
            (file) => AddDevelopmentFolder(folder, file)
        );
    }

    private void AddDevelopmentFolder(string folder, string file = null)
    {
        file = Tools.GetRelativePath(folder, file) ?? file;

        FolderSource plugin = new()
        {
            Name = new DirectoryInfo(folder).Name,
            Folder = folder,
            File = file,
            Enabled = true,
        };

        Sources.Add(plugin);
        RefreshSourcesLists();
    }

    private void AddLocalFile(MyGuiControlButton btn)
    {
        MyGuiSoundManager.PlaySound(GuiSounds.MouseClick);
        Tools.OpenFileDialog(
            "Open a plugin DLL",
            null,
            [new FilePickerFilter { Name = "DLL files (*.dll)", Patterns = ["*.dll"] }],
            AddLocalFile
        );
    }

    private void AddLocalFile(string file)
    {
        file = Path.GetFullPath(file);
        string error = PrebuiltPlugin.ValidateFile(file, out string name);

        if (Sources.OfType<LocalPrebuiltSource>().Any(x => x.Name == name))
            error ??= "This source already exists in the list.";

        if (error is not null)
        {
            MyGuiSandbox.AddScreen(
                MyGuiSandbox.CreateMessageBox(
                    MyMessageBoxStyleEnum.Error,
                    messageCaption: new StringBuilder("Source Error"),
                    messageText: new StringBuilder(error)
                )
            );
            return;
        }

        LocalPrebuiltSource source = new()
        {
            Name = name,
            File = file,
            Enabled = true,
        };

        Sources.Add(source);
        RefreshSourcesLists();
    }

    private void AddRemoteHub(RemoteHubSource source)
    {
        if (Sources.OfType<RemoteHubSource>().Any((x) => x.Repo == source.Repo))
        {
            MyGuiSandbox.CreateMessageBox(
                messageCaption: new StringBuilder("Source Error"),
                messageText: new StringBuilder("This source already exists in the list.")
            );
        }
        else
        {
            Sources.Add(source);
            RefreshSourcesLists();
        }
    }

    private void AddRemoteGit(RemoteGitSource source)
    {
        if (Sources.OfType<RemoteGitSource>().Any((x) => x.Repo == source.Repo))
        {
            MyGuiSandbox.CreateMessageBox(
                messageCaption: new StringBuilder("Source Error"),
                messageText: new StringBuilder("This source already exists in the list.")
            );
        }
        else
        {
            Sources.Add(source);
            RefreshSourcesLists();
        }
    }

    private void AddLocalGit(LocalGitSource source)
    {
        if (Sources.OfType<LocalGitSource>().Any(x => Tools.PathsEqual(x.Folder, source.Folder)))
        {
            MyGuiSandbox.AddScreen(
                MyGuiSandbox.CreateMessageBox(
                    messageCaption: new StringBuilder("Source Error"),
                    messageText: new StringBuilder("This source already exists in the list.")
                )
            );
        }
        else
        {
            Sources.Add(source);
            RefreshSourcesLists();
        }
    }

    private void AddRemotePrebuilt(RemotePrebuiltSource source)
    {
        if (Sources.OfType<RemotePrebuiltSource>().Any(x => x.Url == source.Url))
        {
            MyGuiSandbox.AddScreen(
                MyGuiSandbox.CreateMessageBox(
                    messageCaption: new StringBuilder("Source Error"),
                    messageText: new StringBuilder("This source already exists in the list.")
                )
            );
        }
        else
        {
            Sources.Add(source);
            RefreshSourcesLists();
        }
    }

    private void AddMod(WorkshopSource source)
    {
        if (Sources.OfType<WorkshopSource>().Any((x) => x.ID == source.ID))
        {
            MyGuiSandbox.CreateMessageBox(
                messageCaption: new StringBuilder("Source Error"),
                messageText: new StringBuilder("This source already exists in the list.")
            );
        }
        else
        {
            Sources.Add(source);
            RefreshSourcesLists();
        }
    }
}
