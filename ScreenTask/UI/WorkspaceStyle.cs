using System.Runtime.InteropServices;

namespace ScreenTask.UI;

internal static class WorkspaceStyle
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    internal static void TitleBar(Form window, Palette palette)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) || !window.IsHandleCreated) return;
        int dark = palette == Palette.Dark ? 1 : 0;
        const int immersiveDarkMode = 20;
        DwmSetWindowAttribute(window.Handle, immersiveDarkMode, ref dark, sizeof(int));
    }

    internal static void Dialog(Form window, Palette palette)
    {
        Apply(window, palette);
        TitleBar(window, palette);
        var area = Screen.FromControl(window).WorkingArea;
        var limit = new Size(Math.Max(1, area.Width - 16), Math.Max(1, area.Height - 16));
        window.MinimumSize = new Size(Math.Min(window.MinimumSize.Width, limit.Width), Math.Min(window.MinimumSize.Height, limit.Height));
        window.Size = new Size(Math.Min(window.Width, limit.Width), Math.Min(window.Height, limit.Height));
        window.Location = new Point(Math.Clamp(window.Left, area.Left, Math.Max(area.Left, area.Right - window.Width)),
            Math.Clamp(window.Top, area.Top, Math.Max(area.Top, area.Bottom - window.Height)));
    }

    internal static void Apply(Control root, Palette palette)
    {
        if (root is SourceCard card)
        {
            card.ApplyPalette(palette);
            return;
        }
        if (root is PictureBox) return;
        if (root is WorkspaceTabs tabs) tabs.Colors = palette;
        if (root is Tile tile) tile.Colors = palette;
        if (root is ComboBox combo) combo.FlatStyle = FlatStyle.Flat;
        if (root is TextBoxBase field) field.BorderStyle = BorderStyle.FixedSingle;
        if (root is not TabControl)
        {
            root.BackColor = root switch
            {
                TextBoxBase or ComboBox or ListView => palette.Wash,
                TabPage or FlowLayoutPanel { AutoScroll: true } => palette.Wash,
                WorkspaceSection or Form => palette.Paper,
                _ => root.Parent?.BackColor ?? palette.Paper
            };
            root.ForeColor = palette.Ink;
        }
        foreach (Control child in root.Controls) Apply(child, palette);
        root.Invalidate();
    }

    internal static void Menu(ToolStrip strip, Palette palette)
    {
        strip.Renderer = new ToolStripProfessionalRenderer(new MenuColors(palette)) { RoundedEdges = false };
        strip.BackColor = palette.Paper;
        strip.ForeColor = palette.Ink;
        foreach (ToolStripItem item in strip.Items)
        {
            item.ForeColor = palette.Ink;
            if (item is ToolStripMenuItem menu && menu.HasDropDownItems)
                Menu(menu.DropDown, palette);
        }
    }

    private sealed class MenuColors(Palette colors) : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => colors.Paper;
        public override Color MenuBorder => colors.Line;
        public override Color MenuItemBorder => colors.Line;
        public override Color MenuItemSelected => colors.Wash;
        public override Color MenuItemSelectedGradientBegin => colors.Wash;
        public override Color MenuItemSelectedGradientEnd => colors.Wash;
        public override Color MenuItemPressedGradientBegin => colors.Wash;
        public override Color MenuItemPressedGradientMiddle => colors.Wash;
        public override Color MenuItemPressedGradientEnd => colors.Wash;
        public override Color MenuStripGradientBegin => colors.Paper;
        public override Color MenuStripGradientEnd => colors.Paper;
        public override Color StatusStripGradientBegin => colors.Wash;
        public override Color StatusStripGradientEnd => colors.Wash;
        public override Color ImageMarginGradientBegin => colors.Paper;
        public override Color ImageMarginGradientMiddle => colors.Paper;
        public override Color ImageMarginGradientEnd => colors.Paper;
        public override Color CheckBackground => colors.Action;
        public override Color CheckSelectedBackground => colors.Wash;
        public override Color SeparatorDark => colors.Line;
        public override Color SeparatorLight => colors.Paper;
    }
}

// Preserve GroupBox layout and accessibility while removing the etched frame.
internal sealed class WorkspaceSection : GroupBox
{
    public WorkspaceSection()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        using var title = new Font("Segoe UI Semibold", Font.SizeInPoints + 0.5f);
        var bounds = new Rectangle(Padding.Left, 0, Math.Max(1, Width - Padding.Horizontal), DisplayRectangle.Top);
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        if (RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft | TextFormatFlags.Right;
        TextRenderer.DrawText(e.Graphics, Text.Replace("&&", "&"), title, bounds, ForeColor, flags);
    }
}

internal sealed class WorkspaceTabs : TabControl
{
    internal Palette Colors { get; set; } = Palette.Light;

    public WorkspaceTabs()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Colors.Paper);
        var frame = Rectangle.Inflate(DisplayRectangle, 1, 1);
        using var border = new Pen(Colors.Line);
        e.Graphics.DrawRectangle(border, frame);
        for (int i = 0; i < TabCount; i++)
        {
            using var item = new DrawItemEventArgs(e.Graphics, Font, GetTabRect(i), i, DrawItemState.None);
            OnDrawItem(item);
        }
    }

    protected override void OnSelectedIndexChanged(EventArgs e)
    {
        base.OnSelectedIndexChanged(e);
        Invalidate();
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= TabCount) return;
        bool active = e.Index == SelectedIndex;
        var p = Colors;
        using var fill = new SolidBrush(active ? p.Wash : p.Paper);
        e.Graphics.FillRectangle(fill, e.Bounds);
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        if (RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft;
        TextRenderer.DrawText(e.Graphics, TabPages[e.Index].Text, Font, e.Bounds, active ? p.Action : p.Quiet, flags);
        if (!active) return;
        using var accent = new SolidBrush(p.Action);
        int line = LogicalToDeviceUnits(2);
        e.Graphics.FillRectangle(accent, e.Bounds.Left, e.Bounds.Bottom - line, e.Bounds.Width, line);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, e.Bounds, p.Ink, p.Wash);
    }
}
