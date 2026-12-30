using System;
using System.Linq;
using System.Text;
using Pulsar.Legacy.Extensions;
using Pulsar.Legacy.Loader;
using Pulsar.Legacy.Screens.Sources;
using Pulsar.Shared;
using Pulsar.Shared.Arguments;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;
using Pulsar.Shared.Stats;
using Sandbox.Graphics.GUI;
using VRageMath;

namespace Pulsar.Legacy.Screens;

internal class MainPluginMenu(ConfigManager configManager)
    : PluginScreen(size: new Vector2(1, 0.9f))
{
    private Profile draft = Tools.DeepCopy(configManager.Profiles.Current);

    private readonly PluginList pluginList = configManager.List;
    private readonly ProfilesConfig profiles = configManager.Profiles;
    private readonly SourcesConfig sources = configManager.Sources;

    private MyGuiControlCheckbox consentBox;
    private MyGuiControlParent pluginsPanel;
    private MyGuiControlParent modsPanel;

    public static void Open()
    {
        if (StatsClient.CanSend && !PlayerConsent.ConsentRequested)
        {
            PlayerConsent.ShowDialog(Open);
            return;
        }

        var configManager = ConfigManager.Instance;
        MainPluginMenu menu = new(configManager);
        MyGuiSandbox.AddScreen(menu);
    }

    public override string GetFriendlyName()
    {
        return typeof(MainPluginMenu).FullName;
    }

    public override void UnloadContent()
    {
        base.UnloadContent();
        PlayerConsent.OnConsentChanged -= OnConsentChanged;
    }

    public override void RecreateControls(bool constructor)
    {
        base.RecreateControls(constructor);

        // Top
        string title = ConfigManager.Instance.SafeMode ? "Pulsar (Safe Mode)" : "Pulsar";
        MyGuiControlLabel caption = AddCaption(title, captionScale: 1);
        AddBarBelow(caption);

        // Bottom
        Vector2 bottomMid = new(0, m_size.Value.Y / 2);
        MyGuiControlButton btnApply = new(
            position: new Vector2(bottomMid.X - GuiSpacing, bottomMid.Y - GuiSpacing),
            text: new StringBuilder("Apply"),
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_RIGHT_AND_VERTICAL_BOTTOM,
            onButtonClick: OnApplyClick
        );
        MyGuiControlButton btnCancel = new(
            position: new Vector2(bottomMid.X + GuiSpacing, bottomMid.Y - GuiSpacing),
            text: new StringBuilder("Cancel"),
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_BOTTOM,
            onButtonClick: OnCancelClick
        );
        Controls.Add(btnApply);
        Controls.Add(btnCancel);
        AddBarAbove(btnApply);

        // Center
        var lblPlugins = new MyGuiControlLabel(text: "Plugins");

        MyLayoutTable grid = GetLayoutTableBetween(
            caption,
            btnApply,
            verticalSpacing: GuiSpacing * 2
        );
        grid.SetColumnWidthsNormalized(0.5f, 0.3f, 0.2f);
        grid.SetRowHeightsNormalized(0.05f, 0.95f);

        // Column 1
        grid.Add(lblPlugins, MyAlignH.Center, MyAlignV.Bottom, 0, 0);
        pluginsPanel = new MyGuiControlParent();
        grid.AddWithSize(pluginsPanel, MyAlignH.Center, MyAlignV.Center, 1, 0);
        CreatePluginsPanel(pluginsPanel, false);

        // Column 2
        grid.Add(new MyGuiControlLabel(text: "Mods"), MyAlignH.Center, MyAlignV.Bottom, 0, 1);
        modsPanel = new MyGuiControlParent();
        grid.AddWithSize(modsPanel, MyAlignH.Center, MyAlignV.Center, 1, 1);
        CreatePluginsPanel(modsPanel, true);

        // Column 3
        MyGuiControlParent sidePanel = new();
        grid.AddWithSize(sidePanel, MyAlignH.Center, MyAlignV.Center, 1, 2);
        CreateSidePanel(sidePanel);
    }

    private void CreatePluginsPanel(MyGuiControlParent parent, bool mods)
    {
        Vector2 topLeft = parent.Size * -0.5f;

        MyGuiControlButton btnAdd = new(
            visualStyle: VRage.Game.MyGuiControlButtonStyleEnum.SquareSmall,
            toolTip: mods ? "Add mod" : "Add plugin",
            originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_RIGHT_AND_VERTICAL_TOP,
            onButtonClick: (x) => OpenAddPluginMenu(mods)
        );

        MyGuiControlTable list = CreatePluginTable(parent.Size, btnAdd.Size.Y, mods);
        parent.Controls.Add(list);

        btnAdd.Position = new Vector2(-topLeft.X, topLeft.Y + list.Size.Y);
        AddImageToButton(btnAdd, @"Textures\GUI\Icons\HUD 2017\HealthIcon.png", 0.9f);
        parent.Controls.Add(btnAdd);

        MyGuiControlButton btnOpen = new(
            size: btnAdd.Size,
            visualStyle: VRage.Game.MyGuiControlButtonStyleEnum.SquareSmall,
            toolTip: "Show details",
            onButtonClick: OnPluginOpenClick
        )
        {
            UserData = list,
            Enabled = false,
        };
        PositionToLeft(btnAdd, btnOpen, spacing: GuiSpacing / 5);
        AddImageToButton(btnOpen, @"Textures\GUI\Controls\button_unhide.dds", 0.8f);
        parent.Controls.Add(btnOpen);
        list.ItemSelected += (list, args) =>
        {
            btnOpen.Enabled = TryGetListPlugin(list, args.RowIndex, out _);
        };

        if (mods)
            AddMoveButtons(parent, list, btnOpen);
        else
            AddSettingsButton(parent, list, btnOpen);

        list.ItemDoubleClicked += OnListItemDoubleClicked;
    }

    private void AddSettingsButton(
        MyGuiControlParent parent,
        MyGuiControlTable list,
        MyGuiControlButton btnOpen
    )
    {
        MyGuiControlButton btnSettings = new(
            size: btnOpen.Size,
            visualStyle: VRage.Game.MyGuiControlButtonStyleEnum.SquareSmall,
            toolTip: "Open plugin settings, in-game hotkey: Ctrl+Alt+/",
            onButtonClick: OnPluginSettingsClick
        )
        {
            UserData = list,
            Enabled = false,
        };
        PositionToLeft(btnOpen, btnSettings, spacing: GuiSpacing / 5);
        const string cog = @"Textures\GUI\Icons\HUD 2017\SetupVoxelHand.png";
        AddImageToButton(btnSettings, cog, 1.25f, color: new Vector4(0.99f, 0.83f, 0.78f, 1));
        parent.Controls.Add(btnSettings);
        list.ItemSelected += (list, args) =>
        {
            btnSettings.Enabled =
                TryGetListPlugin(list, args.RowIndex, out PluginData plugin)
                && TryGetPluginInstance(plugin, out PluginInstance instance)
                && instance.HasConfigDialog;
        };
    }

    private void AddMoveButtons(
        MyGuiControlParent parent,
        MyGuiControlTable list,
        MyGuiControlButton btnOpen
    )
    {
        const float spacing = GuiSpacing / 5;

        MyGuiControlButton AddButton(string tip, bool up, bool end)
        {
            var icon = end
                ? MyGuiConstants.TEXTURE_BUTTON_ARROW_DOUBLE
                : MyGuiConstants.TEXTURE_BUTTON_ARROW_SINGLE;
            MyGuiControlButton button = new(
                size: btnOpen.Size,
                visualStyle: VRage.Game.MyGuiControlButtonStyleEnum.SquareSmall,
                toolTip: tip
            )
            {
                Enabled = false,
            };

            float rotation = up ? -MathHelper.PiOver2 : MathHelper.PiOver2;
            AddImageToButton(button, icon.Normal, 1.12f, rotation);
            parent.Controls.Add(button);
            return button;
        }

        var btnBottom = AddButton("Move to bottom", up: false, end: true);
        var btnDown = AddButton("Move down", up: false, end: false);
        var btnUp = AddButton("Move up", up: true, end: false);
        var btnTop = AddButton("Move to top", up: true, end: true);

        PositionToLeft(btnOpen, btnBottom, spacing: spacing * 2);
        PositionToLeft(btnBottom, btnDown, spacing: spacing);
        PositionToLeft(btnDown, btnUp, spacing: spacing);
        PositionToLeft(btnUp, btnTop, spacing: spacing);

        void UpdateButtons()
        {
            int? index = list.SelectedRow is null ? null : list.SelectedRowIndex;
            btnTop.Enabled = btnUp.Enabled = index > 0;
            btnBottom.Enabled = btnDown.Enabled = index < list.RowsCount - 1;
        }

        void Move(Action move)
        {
            move();
            list.ScrollToSelection();
            UpdateButtons();
            SaveModOrder(list);
        }

        btnBottom.ButtonClicked += _ => Move(list.MoveSelectedRowBottom);
        btnDown.ButtonClicked += _ => Move(list.MoveSelectedRowDown);
        btnUp.ButtonClicked += _ => Move(list.MoveSelectedRowUp);
        btnTop.ButtonClicked += _ => Move(list.MoveSelectedRowTop);
        list.ItemSelected += (_, _) => UpdateButtons();
    }

    private void SaveModOrder(MyGuiControlTable list)
    {
        draft.Mods.Clear();
        foreach (var row in Enumerable.Reverse(list.Rows))
        {
            if (row.UserData is ModPlugin mod)
                draft.Mods.Add(new() { Id = mod.WorkshopId });
            else if (row.UserData is ulong id)
                draft.Mods.Add(new() { Id = id });
            else
                draft.WorldModsPosition = draft.Mods.Count;
        }
    }

    private void OpenAddPluginMenu(bool mods)
    {
        AddPluginMenu screen = new(pluginList, mods, draft);
        screen.Closed += Screen_Closed;
        MyGuiSandbox.AddScreen(screen);
    }

    private void Screen_Closed(MyGuiScreenBase source, bool isUnloading)
    {
        RefreshPluginLists();
        source.Closed -= Screen_Closed;
    }

    private void RefreshPluginLists()
    {
        pluginsPanel.Controls.Clear();
        CreatePluginsPanel(pluginsPanel, false);
        modsPanel.Controls.Clear();
        CreatePluginsPanel(modsPanel, true);
    }

    private void OnListItemDoubleClicked(MyGuiControlTable list, MyGuiControlTable.EventArgs args)
    {
        if (TryGetListPlugin(list, args.RowIndex, out PluginData plugin))
            OpenPluginDetails(plugin);
    }

    private void OnPluginSettingsClick(MyGuiControlButton btn)
    {
        if (
            btn.UserData is MyGuiControlTable list
            && TryGetListPlugin(list, out PluginData plugin)
            && TryGetPluginInstance(plugin, out PluginInstance instance)
        )
            instance.OpenConfig();
    }

    private void OnPluginOpenClick(MyGuiControlButton btn)
    {
        if (btn.UserData is MyGuiControlTable list && TryGetListPlugin(list, out PluginData plugin))
            OpenPluginDetails(plugin);
    }

    private bool TryGetPluginInstance(PluginData plugin, out PluginInstance instance)
    {
        return PluginLoader.Instance.TryGetPluginInstance(plugin.Id, out instance);
    }

    private void OpenPluginDetails(PluginData plugin)
    {
        PluginDetailMenu screen = new(plugin, draft);
        screen.Closed += Screen_Closed;
        MyGuiSandbox.AddScreen(screen);
    }

    private bool TryGetListPlugin(MyGuiControlTable list, out PluginData plugin)
    {
        MyGuiControlTable.Row row = list.SelectedRow;
        if (row is null)
        {
            plugin = null;
            return false;
        }

        plugin = row.UserData as PluginData;
        return plugin is not null;
    }

    private bool TryGetListPlugin(MyGuiControlTable list, int index, out PluginData plugin)
    {
        if (index >= 0 && index < list.RowsCount)
        {
            MyGuiControlTable.Row row = list.GetRow(index);
            plugin = row.UserData as PluginData;
            return plugin is not null;
        }

        plugin = null;
        return false;
    }

    private MyGuiControlTable CreatePluginTable(Vector2 parentSize, float bottomPadding, bool mods)
    {
        MyGuiControlTable list = new()
        {
            Position = parentSize * -0.5f, // Top left
            Size = new Vector2(parentSize.X, 0), // VisibleRowsCount controls y size
            OriginAlign = VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_TOP,
        };

        SetTableHeight(list, parentSize.Y - bottomPadding);

        if (mods)
        {
            list.ColumnsCount = 2;
            list.SetCustomColumnWidths([0.7f, 0.3f]);
            list.SetColumnName(0, new StringBuilder("Name"));
            list.SetColumnName(1, new StringBuilder("Enabled"));
        }
        else
        {
            list.ColumnsCount = 4;
            list.SetCustomColumnWidths([0.45f, 0.2f, 0.175f, 0.175f]);
            list.SetColumnName(0, new StringBuilder("Name"));
            list.SetColumnComparison(0, CellTextComparison);
            list.SetColumnName(1, new StringBuilder("Status"));
            list.SetColumnName(2, new StringBuilder("Version"));
            list.SetColumnName(3, new StringBuilder("Enabled"));
            list.SortByColumn(0, MyGuiControlTable.SortStateEnum.Ascending, true);
        }

        PopulateList(list, mods);
        return list;
    }

    #region Side Panel

    private void CreateSidePanel(MyGuiControlParent parent)
    {
        MyLayoutVertical layout = new(parent, 0);

        layout.Add(
            new MyGuiControlButton(
                text: new StringBuilder("Profiles"),
                toolTip: "Load or edit profiles",
                onButtonClick: OnProfilesClick
            ),
            MyAlignH.Center
        );
        AdvanceLayout(ref layout);

        if (Flags.Current.CustomSources)
        {
            layout.Add(
                new MyGuiControlButton(
                    text: new StringBuilder("Sources"),
                    toolTip: "Add or remove plugin sources",
                    onButtonClick: OnSourcesClick
                ),
                MyAlignH.Center
            );
            AdvanceLayout(ref layout);
        }

        if (!StatsClient.CanSend)
            return;

        consentBox = new MyGuiControlCheckbox(
            toolTip: "Consent to use your data for usage tracking",
            isChecked: PlayerConsent.ConsentGiven
        );
        consentBox.IsCheckedChanged += OnConsentBoxChanged;
        PlayerConsent.OnConsentChanged += OnConsentChanged;
        layout.Add(consentBox, MyAlignH.Left);
        MyGuiControlLabel lblConsent = new(text: "Track Usage");
        PositionToRight(consentBox, lblConsent, spacing: 0);
        parent.Controls.Add(lblConsent);
    }

    private void OnConsentChanged()
    {
        UpdateConsentBox(consentBox);
    }

    private void OnConsentBoxChanged(MyGuiControlCheckbox checkbox)
    {
        PlayerConsent.ShowDialog();
        UpdateConsentBox(checkbox);
    }

    private void UpdateConsentBox(MyGuiControlCheckbox checkbox)
    {
        if (checkbox.IsChecked != PlayerConsent.ConsentGiven)
        {
            checkbox.IsCheckedChanged -= OnConsentBoxChanged;
            checkbox.IsChecked = PlayerConsent.ConsentGiven;
            checkbox.IsCheckedChanged += OnConsentBoxChanged;
        }
    }

    private void OnSourcesClick(MyGuiControlButton btn)
    {
        if (sources.ShowWarning)
        {
            SourcesWarningMenu warning = new(
                sources,
                (state) =>
                {
                    if (state == true)
                        OpenSourcesMenu();
                }
            );
            MyGuiSandbox.AddScreen(warning);
        }
        else
            OpenSourcesMenu();
    }

    private void OpenSourcesMenu()
    {
        SourcesMenu screen = new(sources);
        screen.Closed += Screen_Closed;
        MyGuiSandbox.AddScreen(screen);
    }

    private void OnProfilesClick(MyGuiControlButton btn)
    {
        ProfilesMenu screen = new(draft);
        screen.OnDraftChange += ReplaceDraft;
        screen.Closed += Screen_Closed;
        MyGuiSandbox.AddScreen(screen);
    }
    #endregion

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

    private void PopulateList(MyGuiControlTable list, bool mods)
    {
        list.Clear();
        list.Controls.Clear();

        if (mods)
            AddModRows(list);
        else
            AddPluginRows(list);

        bool empty = list.RowsCount == 0;
        if (empty)
        {
            var row = new MyGuiControlTable.Row();
            string helpText = "Click + below to install " + (mods ? "mods" : "plugins");
            row.AddCell(new MyGuiControlTable.Cell(text: helpText, toolTip: helpText));
            list.Add(row);
        }

        for (int i = 1; i < list.ColumnsCount; i++)
            list.SetColumnVisibility(i, !empty);
    }

    private void AddPluginRows(MyGuiControlTable list)
    {
        var selected = pluginList[draft].Where(x => x is not ModPlugin).ToDictionary(x => x.Id);
        foreach (PluginData plugin in selected.Values.OrderBy(x => x.FriendlyName))
            AddRow(list, plugin);

        foreach (Profile.Plugin plugin in draft.Plugins)
        {
            if (selected.ContainsKey(plugin.Id))
                continue;

            var row = new MyGuiControlTable.Row(plugin.Id);
            row.AddCell(new MyGuiControlTable.Cell(plugin.Id, toolTip: plugin.Id));
            row.AddCell(new MyGuiControlTable.Cell("Missing"));
            row.AddCell(new MyGuiControlTable.Cell("N/A"));
            AddEnabledRow(list, row);
        }
    }

    private void AddModRows(MyGuiControlTable list)
    {
        var selected = pluginList[draft].OfType<ModPlugin>().ToDictionary(mod => mod.WorkshopId);
        var order = draft.GetModOrder(selected.Keys);

        if (order.Count == 1)
            return;

        order.Reverse();
        foreach (ulong? id in order)
        {
            if (id is null)
                AddWorldModsRow(list);
            else if (selected.TryGetValue(id.Value, out ModPlugin mod))
                AddRow(list, mod);
            else
            {
                var row = new MyGuiControlTable.Row(id);
                row.AddCell(new MyGuiControlTable.Cell($"{id} (Missing)"));
                AddEnabledRow(list, row);
            }
        }
    }

    private void AddRow(MyGuiControlTable list, PluginData plugin)
    {
        bool supported = plugin.IsSupportedEnvironment();
        bool safeMode = ConfigManager.Instance.SafeMode;
        string tip = safeMode && supported ? "Safe mode is active" : plugin.GetTooltip();

        Color? color = null;
        if (safeMode || !supported)
            color = new(MyGuiConstants.DISABLED_CONTROL_COLOR_MASK_MULTIPLIER);

        var row = new MyGuiControlTable.Row(plugin);
        row.AddCell(
            new MyGuiControlTable.Cell(plugin.FriendlyName, toolTip: tip, textColor: color)
        );

        if (plugin is not ModPlugin)
        {
            string version = plugin.Version?.ToString() ?? "N/A";

            row.AddCell(new MyGuiControlTable.Cell(plugin.StatusString, toolTip: tip));
            row.AddCell(new MyGuiControlTable.Cell(version, toolTip: tip, textColor: color));
        }

        AddEnabledRow(list, row);
    }

    private void AddEnabledRow(MyGuiControlTable list, MyGuiControlTable.Row row)
    {
        var enabledCell = new MyGuiControlTable.Cell();
        var enabledCheckbox = new MyGuiControlCheckbox(isChecked: true)
        {
            UserData = row.UserData,
            Visible = true,
        };
        enabledCheckbox.IsCheckedChanged += OnPluginCheckboxChanged;
        enabledCell.Control = enabledCheckbox;
        list.Controls.Add(enabledCheckbox);
        row.AddCell(enabledCell);
        list.Add(row);
    }

    private static void AddWorldModsRow(MyGuiControlTable list)
    {
        string tip = "Mods supplied by the world or server.\nMove to change their priority.";

        var row = new MyGuiControlTable.Row();
        row.AddCell(new MyGuiControlTable.Cell("World Mods", toolTip: tip));
        var enabledCell = new MyGuiControlTable.Cell(toolTip: tip);
        if (Flags.Current.TrustedMods)
        {
            // Keen's checkbox texture has extra padding on the right.
            MyGuiControlLabel label = new(
                position: new Vector2(-GuiSpacing / 4, 0),
                text: "Trusted",
                originAlign: VRage.Utils.MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_CENTER
            );
            enabledCell.Control = new MyGuiControlParent();
            enabledCell.Control.Elements.Add(label);
        }

        row.AddCell(enabledCell);
        list.Add(row);
    }

    private void OnPluginCheckboxChanged(MyGuiControlCheckbox checkbox)
    {
        if (checkbox.UserData is PluginData plugin)
            plugin.UpdateProfile(draft, checkbox.IsChecked);
        else
            draft.Remove(checkbox.UserData.ToString());

        RefreshPluginLists();
    }

    #region Restart

    private void ReplaceDraft(Profile profile)
    {
        profile.Name = draft.Name;
        draft = profile;
    }

    private void OnCancelClick(MyGuiControlButton btn)
    {
        CloseScreen();
    }

    protected override void Canceling()
    {
        base.Canceling();
    }

    private void OnApplyClick(MyGuiControlButton btn)
    {
        CloseScreen();

        if (!profiles.Apply(draft, pluginList))
            return;

        MyGuiScreenMessageBox restartDialog = MyGuiSandbox.CreateMessageBox(
            MyMessageBoxStyleEnum.Info,
            MyMessageBoxButtonsType.YES_NO,
            new("A restart is required to apply changes. Would you like to restart the game now?"),
            new("Apply Changes?"),
            callback: AskRestartResult
        );

        MyGuiSandbox.AddScreen(restartDialog);
    }

    private void AskRestartResult(MyGuiScreenMessageBox.ResultEnum result)
    {
        if (result == MyGuiScreenMessageBox.ResultEnum.YES)
            LoaderTools.AskToRestart();
    }

    #endregion

    public override void HandleUnhandledInput(bool receivedFocusInThisUpdate)
    {
        Patch.Patch_IngameShortcuts.TryOpenQuickMenu(false);
    }
}
