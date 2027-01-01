using System.Drawing.Drawing2D;

namespace Broadcast;

internal enum Style { Plain, Outline, Primary, Stop }

internal sealed record Palette(Color Paper, Color Wash, Color Ink, Color Quiet, Color Line,
    Color Action, Color OnAction, Color Red, Color Stop, Color Live)
{
    private static Color C(int rgb) => Color.FromArgb(rgb | unchecked((int)0xff000000));
    public static readonly Palette Light = new(Color.White, C(0xf7f9fc), C(0x112d4e), C(0x49617a),
        C(0xd7e0eb), C(0x32659f), Color.White, C(0xad3036), C(0xfcebec), C(0x147351));
    public static readonly Palette Dark = new(C(0x11243b), C(0x162e49), C(0xf9fbff), C(0xb7cbe0),
        C(0x38516c), C(0xa9d1ff), C(0x112d4e), C(0xffb7bb), C(0x532937), C(0x80e4bd));
}

// Keep the native button's keyboard and accessibility behavior.
internal sealed class Tile : Button
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Palette Colors { get; set; } = Palette.Light;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Style Kind { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Glyph { get; set; } = "";
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Image? Picture { get; set; }
    private bool hover;

    public Tile()
    {
        FlatStyle = FlatStyle.Flat;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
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
            Style.Primary => p.Action, Style.Stop => p.Stop, Style.Outline => p.Paper, _ => BackColor
        };
        var ink = Kind switch { Style.Primary => p.OnAction, Style.Stop => p.Red, _ => p.Ink };
        var box = new RectangleF(1, 1, Width - 2, Height - 2);
        var radius = new SizeF(9 * unit, 9 * unit);
        using var brush = new SolidBrush(Picture is null ? fill : Color.White);
        g.FillRoundedRectangle(brush, box, radius);
        if (Picture is not null)
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(Picture, 4, 4, Width - 8, Height - 8);
        }
        else
        {
            if (hover && Enabled)
            {
                using var overlay = new SolidBrush(Color.FromArgb(MouseButtons == MouseButtons.Left ? 43 : 22, ink));
                g.FillRoundedRectangle(overlay, box, radius);
            }
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            using var icons = new Font("Segoe MDL2 Assets", 17 * unit, GraphicsUnit.Pixel);
            int textWidth = TextRenderer.MeasureText(g, Text, Font, Size.Empty, flags).Width;
            int iconWidth = Glyph.Length == 0 ? 0 : (int)((Text.Length == 0 ? 19 : 27) * unit);
            int x = (Width - iconWidth - textWidth) / 2;
            if (!Enabled) ink = p.Quiet;
            TextRenderer.DrawText(g, Glyph, icons, new Rectangle(x, 0, (int)(20 * unit), Height), ink, flags);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x + iconWidth, 0, Width, Height), ink, flags);
        }
        if (Kind == Style.Outline || (Focused && ShowFocusCues))
        {
            using var pen = new Pen(Focused && ShowFocusCues ? ink : p.Line, Focused && ShowFocusCues ? 2 * unit : unit);
            g.DrawRoundedRectangle(pen, box, radius);
        }
    }
}
