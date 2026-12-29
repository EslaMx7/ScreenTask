using System.Drawing.Drawing2D;

namespace ScreenTask.UI;

// A native radio button keeps arrow keys, single selection and UI Automation. It draws a sample of its theme.
internal sealed class ThemeCard : RadioButton
{
    internal Palette Colors { get; set; } = Palette.Light;
    internal required Palette Sample { get; init; }

    public ThemeCard()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int D(int n) => LogicalToDeviceUnits(n);
        bool rtl = RightToLeft == RightToLeft.Yes;
        Rectangle Flip(int x, int y, int width, int height) => new(rtl ? Width - x - width : x, y, width, height);
        void Box(Color color, Rectangle area, int radius)
        {
            using var brush = new SolidBrush(color);
            g.FillRoundedRectangle(brush, area, new Size(D(radius), D(radius)));
        }
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int edge = D(Checked ? 2 : 1);
        using (var outline = new Pen(Checked ? Colors.Action : Colors.Outline, edge))
            g.DrawRoundedRectangle(outline, new Rectangle(edge / 2, edge / 2, Width - edge - 1, Height - edge - 1), new Size(D(14), D(14)));

        int bottom = Height - D(44);
        var window = new Rectangle(D(12), D(12), Width - D(24), bottom - D(14));
        Box(Sample.Wash, window, 10);
        using (var line = new Pen(Sample.Outline)) g.DrawRoundedRectangle(line, window, new Size(D(10), D(10)));
        int inner = window.Width - D(20), rail = inner / 3;
        Box(Sample.Paper, Flip(window.Left + D(10), window.Top + D(10), inner - rail - D(8), window.Height - D(20)), 6);
        int side = window.Left + D(10) + inner - rail;
        Box(Sample.Ink, Flip(side, window.Top + D(12), rail, D(6)), 4);
        Box(Sample.Quiet, Flip(side, window.Top + D(25), rail * 2 / 3, D(5)), 4);
        Box(Sample.Action, Flip(side, window.Bottom - D(26), rail, D(16)), 6);

        var dot = Flip(D(14), bottom + D(12), D(18), D(18));
        using (var ring = new Pen(Checked ? Colors.Action : Colors.Outline, D(2))) g.DrawEllipse(ring, dot);
        if (Checked)
        {
            using var fill = new SolidBrush(Colors.Action);
            g.FillEllipse(fill, Rectangle.Inflate(dot, -D(5), -D(5)));
        }
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        if (rtl) flags |= TextFormatFlags.RightToLeft | TextFormatFlags.Right;
        TextRenderer.DrawText(g, Text, Font, Flip(D(40), bottom, Width - D(52), D(42)), Colors.Ink, flags);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -D(5), -D(5)), Colors.Ink, BackColor);
    }
}
