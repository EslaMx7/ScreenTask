using ScreenTask.Localization;

namespace ScreenTask.UI;

// Use the same results and default actions as the host's existing confirmation handlers.
internal sealed class WorkspacePrompt : Form
{
    internal WorkspacePrompt(string message, string title, MessageBoxButtons buttons, MessageBoxIcon icon,
        MessageBoxDefaultButton defaultButton, Palette palette)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ShowInTaskbar = MinimizeBox = MaximizeBox = ShowIcon = false;
        Font = new Font("Segoe UI", 10);
        int D(int value) => LogicalToDeviceUnits(value);
        bool question = buttons == MessageBoxButtons.YesNo;
        var header = new Label
        {
            Dock = DockStyle.Top,
            Text = title,
            Font = new Font("Segoe UI Semibold", 14),
            AutoSize = true,
            MaximumSize = new Size(D(400), 0),
            UseMnemonic = false
        };
        var body = new TextBox
        {
            Name = "message",
            Text = message.ReplaceLineEndings("\r\n"),
            Multiline = true,
            ReadOnly = true,
            TabStop = false,
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            AccessibleName = title
        };
        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, D(14), 0, 0)
        };
        Tile Action(string key, DialogResult result, Style style)
        {
            var tile = new Tile
            {
                Name = result.ToString(),
                Text = LocalizationService.Get(key),
                DialogResult = result,
                Kind = style,
                AutoSize = true,
                MinimumSize = new Size(D(96), D(38)),
                Margin = new Padding(D(5))
            };
            actions.Controls.Add(tile);
            return tile;
        }
        bool exiting = question && title == LocalizationService.Get(StringKeys.DialogExitConfirmTitle);
        var primary = Action(exiting ? StringKeys.StudioExit : question ? StringKeys.DialogYes : StringKeys.DialogClose,
            question ? DialogResult.Yes : DialogResult.OK, Style.Primary);
        var cancel = question ? Action(exiting ? StringKeys.StudioKeep : StringKeys.DialogNo, DialogResult.No, Style.Outline) : primary;
        if (defaultButton == MessageBoxDefaultButton.Button2 && question)
        {
            primary.Kind = exiting ? Style.Stop : Style.Outline;
            cancel.Kind = Style.Primary;
        }
        AcceptButton = defaultButton == MessageBoxDefaultButton.Button2 ? cancel : primary;
        CancelButton = cancel;
        Padding = new Padding(D(24));
        int textHeight = TextRenderer.MeasureText(message, Font, new Size(D(360), int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        if (textHeight > D(300)) body.ScrollBars = ScrollBars.Vertical;
        ClientSize = new Size(D(450), Math.Clamp(textHeight + D(174), D(222), D(485)));
        header.Padding = new Padding(0, 0, 0, D(12));
        Controls.AddRange([body, header, actions]);
        LocalizationService.ApplyFormDirection(this);
        Load += (_, _) =>
        {
            WorkspaceStyle.Dialog(this, palette);
            body.BorderStyle = BorderStyle.None;
            body.BackColor = palette.Paper;
            body.ForeColor = palette.Quiet;
            header.ForeColor = icon is MessageBoxIcon.Warning or MessageBoxIcon.Error ? palette.Red : palette.Ink;
            ActiveControl = (Control?)AcceptButton;
        };
    }
}
