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
        if (root is WorkspaceSwitch toggle) toggle.Colors = palette;
        if (root is WorkspaceSection section) section.Colors = palette;
        if (root is WorkspaceTabs tabs) tabs.Colors = palette;
        if (root is Tile tile) tile.Colors = palette;
        if (root is WorkspaceCombo combo) combo.Colors = palette;
        if (root is not TabControl)
        {
            root.BackColor = root switch
            {
                _ when IsField(root) => palette.Wash,
                TabPage or FlowLayoutPanel { AutoScroll: true } => palette.Wash,
                WorkspaceSection or Form => palette.Paper,
                _ => root.Parent?.BackColor ?? palette.Paper
            };
            root.ForeColor = palette.Ink;
        }
        foreach (Control child in root.Controls) Apply(child, palette);
        if (root is Panel or WorkspaceSection) FrameFields(root);
        root.Invalidate();
    }

    // Draw outside the native window so selection, disabled states and dropdown arrows stay intact.
    private static bool IsField(Control control) => control is ComboBox or NumericUpDown or TextBoxBase or ListView;

    internal static void FrameFields(Control parent)
    {
        bool hasFields = false;
        foreach (Control field in parent.Controls)
        {
            if (!IsField(field)) continue;
            hasFields = true;
            if (field is TextBoxBase text) text.BorderStyle = BorderStyle.FixedSingle;
            if (field is NumericUpDown number) number.BorderStyle = BorderStyle.FixedSingle;
            if (parent is TableLayoutPanel)
            {
                var m = field.Margin;
                field.Margin = new Padding(Math.Max(m.Left, 2), Math.Max(m.Top, 2), Math.Max(m.Right, 2), Math.Max(m.Bottom, 2));
            }
            field.Enter -= RefreshFrame;
            field.Leave -= RefreshFrame;
            field.Enter += RefreshFrame;
            field.Leave += RefreshFrame;
            field.LocationChanged -= RefreshFieldLayout;
            field.SizeChanged -= RefreshFieldLayout;
            field.VisibleChanged -= RefreshFieldLayout;
            field.LocationChanged += RefreshFieldLayout;
            field.SizeChanged += RefreshFieldLayout;
            field.VisibleChanged += RefreshFieldLayout;
        }
        if (!hasFields || parent is WorkspaceSection) return;
        parent.Resize -= RefreshPanel;
        parent.Resize += RefreshPanel;
        parent.Paint -= PaintFrames;
        parent.Paint += PaintFrames;
        parent.Invalidate();
    }

    private static void RefreshPanel(object? sender, EventArgs e) => (sender as Control)?.Invalidate();

    // The previous outline lies outside both the native field and its new bounds.
    private static void RefreshFieldLayout(object? sender, EventArgs e) => (sender as Control)?.Parent?.Invalidate();

    private static void RefreshFrame(object? sender, EventArgs e)
    {
        if (sender is Control field) field.Parent?.Invalidate(Rectangle.Inflate(field.Bounds, 3, 3));
    }

    internal static void PaintFrames(object? sender, PaintEventArgs e)
    {
        if (sender is not Control parent) return;
        foreach (Control field in parent.Controls)
        {
            if (!IsField(field) || !field.Visible) continue;
            var palette = field.BackColor == Palette.Dark.Wash ? Palette.Dark : Palette.Light;
            var color = field.ContainsFocus ? palette.Action : palette.Outline;
            int width = Math.Clamp(field.LogicalToDeviceUnits(1), 1, 2);
            ControlPaint.DrawBorder(e.Graphics, Rectangle.Inflate(field.Bounds, width, width),
                color, width, ButtonBorderStyle.Solid, color, width, ButtonBorderStyle.Solid,
                color, width, ButtonBorderStyle.Solid, color, width, ButtonBorderStyle.Solid);
        }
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
    internal Palette Colors { get; set; } = Palette.Light;

    public WorkspaceSection()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var pen = new Pen(Colors.Line, LogicalToDeviceUnits(1));
        int diameter = LogicalToDeviceUnits(14);
        e.Graphics.DrawRoundedRectangle(pen, new Rectangle(0, 0, Width - 1, Height - 1), new Size(diameter, diameter));
        using var title = new Font("Segoe UI Semibold", Font.SizeInPoints + 0.5f);
        var bounds = new Rectangle(Padding.Left, 0, Math.Max(1, Width - Padding.Horizontal), DisplayRectangle.Top);
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        if (RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft | TextFormatFlags.Right;
        TextRenderer.DrawText(e.Graphics, Text.Replace("&&", "&"), title, bounds, ForeColor, flags);
        WorkspaceStyle.PaintFrames(this, e);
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
