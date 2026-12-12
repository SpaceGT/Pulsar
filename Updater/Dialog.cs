using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Pulsar.Updater;

// Same look as Interface/PromptWindow.axaml. Can't just ask the Interface process here
// since the updater might be in the middle of overwriting it.
internal static class Dialog
{
    private const int ContentLeft = 80;
    private const int ContentWidth = 456;

    private static readonly Color Background = Color.FromArgb(0x14, 0x14, 0x14);
    private static readonly Color Footer = Color.FromArgb(0x1C, 0x1C, 0x1C);
    private static readonly Color ButtonBack = Color.FromArgb(0x2A, 0x2A, 0x2A);
    private static readonly Color ButtonBorder = Color.FromArgb(0x3C, 0x3C, 0x3C);
    private static readonly Color Accent = Color.FromArgb(0x2F, 0x6F, 0xDE);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static DialogResult Show(string message, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
    {
        using Font font = new("Segoe UI", 10f);
        using Font captionFont = new("Segoe UI", 13f, FontStyle.Bold);
        using Font glyphFont = new("Segoe UI", 13f, FontStyle.Bold);
        using Form form = new()
        {
            Text = "Pulsar Updater",
            Font = font,
            BackColor = Background,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterScreen,
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath),
        };
        form.HandleCreated += (_, _) => UseDarkTitleBar(form);

        (string glyph, Color color) = icon switch
        {
            MessageBoxIcon.Error => ("X", Color.Firebrick),
            MessageBoxIcon.Warning => ("!", Color.DarkOrange),
            MessageBoxIcon.Question => ("?", Color.DodgerBlue),
            _ => ("i", Color.DodgerBlue),
        };
        Panel badge = new() { Location = new Point(24, 24), Size = new Size(40, 40) };
        badge.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using SolidBrush brush = new(color);
            e.Graphics.FillEllipse(brush, 0, 0, 39, 39);
            TextRenderer.DrawText(e.Graphics, glyph, glyphFont, new Rectangle(0, 0, 40, 40), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };

        Label captionLabel = TextLabel(caption, captionFont, Color.White, 24);
        Label messageLabel = TextLabel(message, font, Color.FromArgb(0xC8, 0xC8, 0xC8), captionLabel.Bottom + 8);

        Panel footer = new() { Dock = DockStyle.Bottom, Height = 62, BackColor = Footer };
        footer.Paint += (_, e) =>
        {
            using Pen pen = new(ButtonBack);
            e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
        };

        form.ClientSize = new Size(ContentLeft + ContentWidth + 24, Math.Max(messageLabel.Bottom, 64) + 20 + footer.Height);
        form.Controls.AddRange([badge, captionLabel, messageLabel, footer]);

        Button[] row = buttons == MessageBoxButtons.YesNo
            ? [MakeButton("Yes", DialogResult.Yes, true), MakeButton("No", DialogResult.No, false)]
            : [MakeButton("OK", DialogResult.OK, true)];
        int x = form.ClientSize.Width - 24;
        for (int i = row.Length - 1; i >= 0; i--)
        {
            x -= row[i].Width;
            row[i].Location = new Point(x, 14);
            x -= 8;
            footer.Controls.Add(row[i]);
        }

        // Enter and Escape both hit the last button, so a stray keypress answers No.
        form.AcceptButton = form.CancelButton = row[row.Length - 1];
        return form.ShowDialog();
    }

    private static Label TextLabel(string text, Font font, Color color, int top)
    {
        Label label = new()
        {
            Text = text,
            Font = font,
            ForeColor = color,
            AutoSize = true,
            MaximumSize = new Size(ContentWidth, 0),
            Location = new Point(ContentLeft, top),
        };
        label.Size = label.GetPreferredSize(new Size(ContentWidth, 0));
        return label;
    }

    private static Button MakeButton(string text, DialogResult result, bool accent)
    {
        Button button = new()
        {
            Text = text,
            DialogResult = result,
            Size = new Size(96, 34),
            FlatStyle = FlatStyle.Flat,
            ForeColor = Color.White,
            BackColor = accent ? Accent : ButtonBack,
            UseVisualStyleBackColor = false,
        };
        button.FlatAppearance.BorderColor = accent ? Accent : ButtonBorder;
        return button;
    }

    private static void UseDarkTitleBar(Form form)
    {
        try
        {
            int enabled = 1;
            DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int));
        }
        catch (Exception)
        {
            // Older Windows and some Wine builds don't have this. Light title bar is fine there.
        }
    }
}
