using System;
using System.IO;
using System.Text;
using Pulsar.Shared.Config;
using Pulsar.Shared.Data;
using Sandbox.Graphics.GUI;
using VRageMath;

namespace Pulsar.Legacy.Screens.Sources;

internal class AddRemotePrebuiltMenu(Action<RemotePrebuiltSource> onAdd)
    : PluginScreen(size: new Vector2(0.5f, 0.38f))
{
    private readonly Action<RemotePrebuiltSource> AddSource = onAdd;

    private MyGuiControlTextbox UrlInput;
    private MyGuiControlTextbox HashInput;

    private MyGuiControlButton CancelButton;
    private MyGuiControlButton AddButton;

    public override string GetFriendlyName()
    {
        return typeof(AddRemotePrebuiltMenu).FullName;
    }

    public override void RecreateControls(bool constructor)
    {
        base.RecreateControls(constructor);

        MyGuiControlLabel caption = AddCaption("Prebuilt (Remote)", captionScale: 1.2f);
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

        MyLayoutTable grid = GetLayoutTableBetween(
            caption,
            CancelButton,
            verticalSpacing: GuiSpacing * 2
        );
        grid.SetColumnWidthsNormalized(1f);
        grid.SetRowHeightsNormalized(0.25f, 0.25f, 0.25f, 0.25f);
        grid.Add(
            new MyGuiControlLabel(text: "Download URL"),
            MyAlignH.Center,
            MyAlignV.Center,
            0,
            0
        );
        UrlInput = new MyGuiControlTextbox();
        grid.AddWithSize(UrlInput, MyAlignH.Center, MyAlignV.Center, 1, 0);
        grid.Add(
            new MyGuiControlLabel(text: "SHA-256 (optional)"),
            MyAlignH.Center,
            MyAlignV.Center,
            2,
            0
        );
        HashInput = new MyGuiControlTextbox();
        grid.AddWithSize(HashInput, MyAlignH.Center, MyAlignV.Center, 3, 0);
    }

    private void OnAddClick()
    {
        try
        {
            string sha256 = string.IsNullOrWhiteSpace(HashInput.Text)
                ? null
                : HashInput.Text.Trim();
            Uri uri = PrebuiltPlugin.Validate(UrlInput.Text.Trim(), sha256);
            RemotePrebuiltSource source = new()
            {
                Name = Path.GetFileName(uri.LocalPath),
                Url = uri.AbsoluteUri,
                Sha256 = sha256,
                Enabled = true,
            };

            AddSource(source);
            CloseScreen();
        }
        catch (InvalidDataException e)
        {
            MyGuiSandbox.AddScreen(
                MyGuiSandbox.CreateMessageBox(
                    MyMessageBoxStyleEnum.Error,
                    messageCaption: new StringBuilder("Source Error"),
                    messageText: new StringBuilder(e.Message)
                )
            );
        }
    }
}
