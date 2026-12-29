using System;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;

namespace ScreenTask.UI;

internal enum Style { Plain, Outline, Primary, Stop, Selected }

internal sealed record Palette(Color Paper, Color Wash, Color Ink, Color Quiet, Color Line,
    Color Action, Color OnAction, Color Red, Color Stop, Color Live)
{
    internal Color Outline => this == Dark ? C(0x829db9) : C(0x748aa3);
    private static Color C(int rgb) => Color.FromArgb(rgb | unchecked((int)0xff000000));
    public static readonly Palette Light = new(Color.White, C(0xf7f9fc), C(0x112d4e), C(0x49617a),
        C(0xd7e0eb), C(0x205ec3), Color.White, C(0xad3036), C(0xbf253c), C(0x147351));
    public static readonly Palette Dark = new(C(0x11243b), C(0x162e49), C(0xf9fbff), C(0xb7cbe0),
        C(0x38516c), C(0xa9d1ff), C(0x112d4e), C(0xffb7bb), C(0xbf253c), C(0x80e4bd));
}

// Keep the native button's keyboard and accessibility behavior.
internal sealed class Tile : Button
{
    internal Palette Colors { get; set; } = Palette.Light;
    internal Style Kind { get; set; }
    internal string Glyph { get; set; } = "";
    internal string? Caption { get; set; }
    internal bool AlignStart { get; set; }
    private bool hover;

    public Tile()
    {
        FlatStyle = FlatStyle.Flat;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var size = base.GetPreferredSize(proposedSize);
        if (!AutoSize) return size;
        var text = TextRenderer.MeasureText(Caption ?? Text, Font);
        return new Size(Math.Max(size.Width, text.Width + LogicalToDeviceUnits(Glyph.Length == 0 ? 26 : 50)),
            Math.Max(size.Height, LogicalToDeviceUnits(36)));
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = Colors;
        float unit = DeviceDpi / 96f;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var fill = Kind switch
        {
            Style.Primary => p.Action,
            Style.Stop => p.Stop,
            Style.Selected => p == Palette.Dark ? Color.FromArgb(35, 63, 98) : Color.FromArgb(233, 241, 255),
            Style.Outline => p.Paper,
            _ => BackColor
        };
        var ink = Kind switch { Style.Primary => p.OnAction, Style.Stop => Color.White, Style.Selected => p.Action, _ => p.Ink };
        if (!Enabled)
        {
            ink = p.Quiet;
            if (Kind is Style.Primary or Style.Stop) fill = p.Line;
        }
        var box = new RectangleF(1, 1, Width - 2, Height - 2);
        var radius = new SizeF(9 * unit, 9 * unit);
        using var brush = new SolidBrush(fill);
        g.FillRoundedRectangle(brush, box, radius);
        string caption = Caption ?? Text;
        if (hover && Enabled)
        {
            using var overlay = new SolidBrush(Color.FromArgb(MouseButtons == MouseButtons.Left ? 43 : 22, ink));
            g.FillRoundedRectangle(overlay, box, radius);
        }
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        using var icons = new Font("Segoe MDL2 Assets", 17 * unit, GraphicsUnit.Pixel);
        int textWidth = TextRenderer.MeasureText(g, caption, Font, Size.Empty, flags).Width;
        int iconWidth = string.IsNullOrEmpty(Glyph) ? 0 : (int)((caption.Length == 0 ? 19 : 27) * unit);
        int x = AlignStart ? LogicalToDeviceUnits(10) : Math.Max(3, (Width - iconWidth - textWidth) / 2);
        bool rtl = RightToLeft == RightToLeft.Yes && caption.Length != 0;
        TextRenderer.DrawText(g, Glyph, icons, new Rectangle(rtl ? Width - x - (int)(20 * unit) : x, 0, (int)(20 * unit), Height), ink, flags);
        TextRenderer.DrawText(g, caption, Font, new Rectangle(rtl ? x : x + iconWidth, 0, Math.Max(1, Width - 2 * x - iconWidth), Height), ink, flags | TextFormatFlags.EndEllipsis | (rtl ? TextFormatFlags.RightToLeft | TextFormatFlags.Right : 0));
        if (Kind == Style.Outline || (Focused && ShowFocusCues))
        {
            using var pen = new Pen(Focused && ShowFocusCues ? p.Ink : p.Outline, Focused && ShowFocusCues ? 2 * unit : unit);
            g.DrawRoundedRectangle(pen, box, radius);
        }
    }
}
