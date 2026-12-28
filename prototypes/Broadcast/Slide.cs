using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Broadcast;

// Generated once. The prototype never reads a display or application window.
internal static class Slide
{
    public static Bitmap Create(bool alternate)
    {
        var image = new Bitmap(1600, 900);
        using var g = Graphics.FromImage(image);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var random = new Random(183);
        Color Choose(int warm, int cool) => Color.FromArgb((alternate ? cool : warm) | unchecked((int)0xff000000));
        using var sky = new LinearGradientBrush(new Rectangle(0, 0, 1600, 900),
            Choose(0xffdeb5, 0x83b7c7), Choose(0xff8b60, 0xf6eacf), 90f);
        g.FillRectangle(sky, 0, 0, 1600, 900);
        using var sun = new SolidBrush(Choose(0xf36334, 0xfff0c3));
        g.FillEllipse(sun, 1026, 125, 328, 328);

        void Ridge(Color color, bool trees, params (int X, int Y)[] peaks)
        {
            using var brush = new SolidBrush(color);
            List<Point> points = [new(0, 900)];
            for (int i = 1; i < peaks.Length; i++)
            {
                var (x, y) = peaks[i - 1];
                var (end, height) = peaks[i];
                for (int j = x; j < end; j += 2)
                {
                    int ground = y + (height - y) * (j - x) / (end - x)
                        + (int)(Math.Sin(j / 13d) * 5 + Math.Sin(j / 6d) * 3) + random.Next(8);
                    points.Add(new(j, ground));
                    if (!trees || j % 6 != 0) continue;
                    int size = (int)((.08 + Math.Pow(random.NextDouble(), 4)) * (.2 + Math.Abs(j - 680) / 660d) * 155);
                    for (int t = 0; t < 4; t++)
                    {
                        int half = size * (5 - t) / 22;
                        int bottom = ground - t * size / 5;
                        g.FillPolygon(brush, new Point[] { new(j - half, bottom), new(j, bottom - size / 2), new(j + half, bottom) });
                    }
                }
            }
            points.Add(new(1600, 900));
            g.FillPolygon(brush, points.ToArray());
        }

        Ridge(Choose(0xe68760, 0x85a4a2), false, (0,470),(160,432),(340,535),(600,380),(750,473),(950,350),(1120,500),(1600,305));
        Ridge(Choose(0x874357, 0x386678), false, (0,565),(330,475),(430,520),(670,431),(741,462),(1010,210),(1090,300),(1130,275),(1300,471),(1500,360),(1600,400));
        foreach (var (x, y, scale) in new[] { (1010,212,155), (1130,275,79), (670,431,46), (1500,360,72) })
        {
            for (int i = 0; i < 32; i++)
            {
                int d = random.Next(scale);
                g.FillPolygon(i % 3 == 0 ? Brushes.PeachPuff : Brushes.Bisque, new Point[] {
                    new(x - d, y + d + 5), new(x - d - random.Next(scale / 2), y + d + random.Next(scale / 2)),
                    new(x - d + scale / 6, y + d), new(x + 6, y + 12) });
            }
        }
        Ridge(Choose(0x48364b, 0x264e56), false, (0,450),(160,530),(300,556),(610,700),(920,545),(1060,580),(1390,390),(1600,270));
        Ridge(Color.FromArgb(35,51,68), false, (0,550),(310,706),(590,760),(850,700),(1140,600),(1460,580),(1600,450));
        Ridge(Color.FromArgb(16,37,51), true, (0,646),(230,739),(580,856),(890,808),(1380,673),(1600,585));
        using var ink = new SolidBrush(Color.FromArgb(32,43,57));
        void Print(string text, string face, int size, FontStyle style, int y, Brush brush)
        {
            using var font = new Font(face, size, style, GraphicsUnit.Pixel);
            g.DrawString(text, font, brush, 88 - size / 5, y);
        }
        Print(alternate ? "02    /    F I E L D   N O T E S" : "01    /    F I E L D   N O T E S", "Arial", 26, FontStyle.Bold, 78, ink);
        Print(alternate ? "The Alps" : "Dolomites", "Georgia", 143, FontStyle.Italic, 121, ink);
        Print(alternate ? "A journey through Switzerland" : "A journey through northern Italy", "Arial", 34, FontStyle.Regular, 309, ink);
        g.FillRectangle(Brushes.Cornsilk, 88, 777, 68, 4);
        Print("ALPINE JOURNAL     /     VOL. 04", "Arial", 22, FontStyle.Bold, 809, Brushes.Cornsilk);
        return image;
    }
}
