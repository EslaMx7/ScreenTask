namespace ScreenTask.UI;

// Keep keyboard activation, checked state and UI Automation on the native checkbox.
internal sealed class WorkspaceSwitch : CheckBox
{
    internal Palette Colors { get; set; } = Palette.Light;

    public WorkspaceSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (SystemInformation.HighContrast)
        {
            base.OnPaint(e);
            return;
        }
        var g = e.Graphics;
        g.Clear(BackColor);
        int D(int n) => LogicalToDeviceUnits(n);
        bool rtl = RightToLeft == RightToLeft.Yes;
        int left = rtl ? D(2) : Width - D(38);
        int top = (Height - D(20)) / 2;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(Checked && Enabled ? Colors.Action : Colors.Outline);
        g.FillRoundedRectangle(brush, new Rectangle(left, top, D(36), D(20)), new Size(D(20), D(20)));
        brush.Color = Checked && Enabled ? Colors.OnAction : Colors.Paper;
        g.FillEllipse(brush, left + D(Checked != rtl ? 19 : 3), top + D(3), D(14), D(14));
        var bounds = new Rectangle(rtl ? D(48) : 0, 0, Math.Max(1, Width - D(48)), Height);
        var flags = TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        if (rtl) flags |= TextFormatFlags.RightToLeft | TextFormatFlags.Right;
        TextRenderer.DrawText(g, Text, Font, bounds, Enabled ? ForeColor : Colors.Quiet, flags);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g, ClientRectangle, Colors.Ink, BackColor);
    }
}