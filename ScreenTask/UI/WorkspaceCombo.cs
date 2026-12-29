namespace ScreenTask.UI;

// Windows visual styles ignore BackColor on a closed drop-down list, so paint it with the app palette.
// Selection, keyboard input, the open list and UI Automation stay native.
internal sealed class WorkspaceCombo : ComboBox
{
    internal Palette Colors { get; set; } = Palette.Light;

    private Palette Active => SystemInformation.HighContrast
        ? Colors with
        {
            Wash = SystemColors.Window,
            Ink = SystemColors.WindowText,
            Quiet = SystemColors.GrayText,
            Action = SystemColors.Highlight,
            OnAction = SystemColors.HighlightText
        }
        : Colors;

    public WorkspaceCombo()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        FitRows();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        FitRows();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        FitRows();
    }

    private void FitRows()
    {
        if (IsHandleCreated) ItemHeight = Math.Max(1, Font.Height + LogicalToDeviceUnits(1));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int D(int n) => LogicalToDeviceUnits(n);
        bool rtl = RightToLeft == RightToLeft.Yes;
        var ink = Enabled ? Active.Ink : Active.Quiet;
        g.Clear(Active.Wash);
        int arrow = D(24);
        DrawLabel(g, SelectedIndex < 0 ? "" : GetItemText(SelectedItem),
            new Rectangle(rtl ? arrow : D(4), 0, Math.Max(1, Width - arrow - D(4)), Height), ink);
        float x = rtl ? D(12) : Width - D(12), y = Height / 2f;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var pen = new Pen(ink, D(3) / 2f);
        g.DrawLines(pen, [new PointF(x - D(4), y - D(2)), new PointF(x, y + D(2)), new PointF(x + D(4), y - D(2))]);
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        // Windows can repaint the closed field outside WM_PAINT.
        if ((e.State & DrawItemState.ComboBoxEdit) != 0)
        {
            Invalidate();
            return;
        }
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using var fill = new SolidBrush(selected ? Active.Action : Active.Wash);
        e.Graphics.FillRectangle(fill, e.Bounds);
        if (e.Index < 0 || e.Index >= Items.Count) return;
        DrawLabel(e.Graphics, GetItemText(Items[e.Index]),
            Rectangle.Inflate(e.Bounds, -LogicalToDeviceUnits(4), 0), selected ? Active.OnAction : Active.Ink);
    }

    private void DrawLabel(Graphics g, string? text, Rectangle bounds, Color ink)
    {
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        if (RightToLeft == RightToLeft.Yes)
        {
            flags |= TextFormatFlags.Right;
            // Device and adapter names are mostly Latin. Only reorder text that contains right-to-left letters.
            if (text != null && text.Any(c => c is >= '\u0590' and <= '\u08FF')) flags |= TextFormatFlags.RightToLeft;
        }
        TextRenderer.DrawText(g, text, Font, bounds, ink, flags);
    }

    protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnDropDownClosed(EventArgs e) { base.OnDropDownClosed(e); Invalidate(); }
}
