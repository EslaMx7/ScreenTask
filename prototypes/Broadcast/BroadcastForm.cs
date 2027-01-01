using System.Drawing.Drawing2D;
using QRCoder;

namespace Broadcast;

internal sealed class BroadcastForm : Form
{
    private const string Address = "192.0.2.24:7070";
    private const string Link = "http://" + Address;
    private readonly Bitmap[] slides = [Slide.Create(false), Slide.Create(true)];
    private readonly Bitmap logo;
    private readonly Bitmap qr;
    private readonly ToolTip tips = new();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 500 };
    private readonly Dictionary<string, Tile> buttons = [];
    private Palette colors = Palette.Light;
    private bool live = true, frozen, audio, alternate, pin = true;
    private DateTime started = DateTime.UtcNow.AddSeconds(-754);
    private DateTime copiedUntil;
    private readonly List<string> guests = ["Windows PC", "iPhone", "Android tablet"];
    private float Unit => DeviceDpi / 96f;
    private int Px(float value) => (int)Math.Round(value * Unit);
    private int Rail => Math.Clamp((int)(ClientSize.Width / Unit * .31), 224, 330);

    public BroadcastForm()
    {
        Text = "ScreenTask  ·  Broadcast prototype 01  ·  Simulated session";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        using var stream = typeof(BroadcastForm).Assembly.GetManifestResourceStream("logo.png")
            ?? throw new InvalidOperationException("Missing ScreenTask logo.");
        using var image = Image.FromStream(stream);
        logo = new Bitmap(image);
        using var data = QRCodeGenerator.GenerateQrCode(Link, QRCodeGenerator.ECCLevel.M);
        using var code = new PngByteQRCode(data);
        using var png = new MemoryStream(code.GetGraphic(10));
        using var bitmap = new Bitmap(png);
        qr = new Bitmap(bitmap);
        Add("viewers", "Connected viewers", "\uE716", Style.Outline, Viewers);
        Add("theme", "Switch theme", "", Style.Plain, () => colors = colors == Palette.Light ? Palette.Dark : Palette.Light);
        Add("settings", "Session settings", "\uE713", Style.Plain, Settings);
        Add("source", "Change", "\uE7F4", Style.Outline, Sources);
        Add("qr", "Enlarge sample QR code", "", Style.Plain, Enlarge).Picture = qr;
        Add("copy", "Copy link", "\uE8C8", Style.Primary, CopyLink);
        Add("pin", "Toggle sample PIN", "", Style.Outline, () => pin = !pin);
        Add("audio", "Toggle audio", "", Style.Plain, () => audio = !audio);
        Add("freeze", "Freeze", "", Style.Plain, () => frozen = !frozen);
        Add("share", "Stop sharing", "", Style.Stop, ToggleSharing);
        MinimumSize = SizeFromClientSize(new Size(Px(710), Px(488)));
        var area = Screen.FromControl(this).WorkingArea;
        ClientSize = new Size(Math.Min(Px(914), area.Width - Px(48)), Math.Min(Px(570), area.Height - Px(84)));
        DpiChanged += (_, _) =>
        {
            MinimumSize = SizeFromClientSize(new Size(Px(710), Px(488)));
            RefreshState();
        };
        timer.Tick += (_, _) =>
        {
            if (live) Invalidate(new Rectangle(0, 0, ClientSize.Width, Px(62)));
            if (copiedUntil != default && DateTime.UtcNow >= copiedUntil)
            {
                copiedUntil = default;
                RefreshState();
            }
        };
        timer.Start();
        RefreshState();
    }

    private Tile Add(string id, string title, string glyph, Style style, Action click)
    {
        var tile = new Tile { Name = id, AccessibleName = title, Text = title, Glyph = glyph, Kind = style };
        tile.Click += (_, _) => { click(); RefreshState(); };
        tips.SetToolTip(tile, title);
        buttons.Add(id, tile);
        Controls.Add(tile);
        return tile;
    }

    private void ToggleSharing()
    {
        live = !live;
        frozen = false;
        started = DateTime.UtcNow;
        guests.Clear();
        if (live) guests.AddRange(["Windows PC", "iPhone", "Android tablet"]);
    }

    private void CopyLink()
    {
        try
        {
            Clipboard.SetText(Link);
            copiedUntil = DateTime.UtcNow.AddSeconds(2);
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            MessageBox.Show(this, Link, "Clipboard busy. Copy this sample address.");
        }
    }

    private void RefreshState()
    {
        BackColor = colors.Paper;
        void Set(string id, string text, string glyph, string? title = null)
        {
            var tile = buttons[id];
            tile.Text = text;
            tile.Glyph = glyph;
            tile.AccessibleName = title ?? text;
            tips.SetToolTip(tile, title ?? text);
        }
        Set("viewers", guests.Count.ToString(), "\uE716", $"Connected viewers ({guests.Count})");
        Set("theme", "", colors == Palette.Light ? "\uE708" : "\uE706", "Switch theme");
        Set("settings", "", "\uE713", "Session settings");
        Set("pin", pin ? "PIN on" : "PIN off", "");
        Set("audio", audio ? "Audio on" : "Audio off", audio ? "\uE767" : "\uE74F");
        Set("freeze", frozen ? "Resume" : "Freeze", frozen ? "\uE768" : "\uE769");
        Set("share", live ? "Stop sharing" : "Start sharing", live ? "\uE71A" : "\uE768");
        Set("copy", copiedUntil == default ? "Copy link" : "Copied", copiedUntil == default ? "\uE8C8" : "\uE73E");
        buttons["freeze"].Enabled = live;
        buttons["share"].Kind = live ? Style.Stop : Style.Primary;
        foreach (var (id, tile) in buttons)
        {
            tile.Colors = colors;
            tile.BackColor = id is "theme" or "settings" or "viewers" or "source" ? colors.Paper : colors.Wash;
            if (tile.Font.SizeInPoints != 10 || tile.Font.Name != "Segoe UI Semibold")
                tile.Font = new Font("Segoe UI Semibold", 10);
        }
        PositionButtons();
        Invalidate(true);
    }

    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        if (buttons?.Count == 10) PositionButtons();
    }

    private void PositionButtons()
    {
        int w = (int)(ClientSize.Width / Unit), h = (int)(ClientSize.Height / Unit);
        int left = w - Rail, mid = (h - 4) / 2;
        int size = Math.Clamp(h - 376, 108, Math.Min(Rail - 48, 210));
        void Place(string id, int x, int y, int width, int height = 40) =>
            buttons[id].SetBounds(Px(x), Px(y), Px(width), Px(height));
        Place("viewers", w - 170, 12, 66);
        Place("theme", w - 98, 12, 38);
        Place("settings", w - 56, 12, 38);
        Place("source", left - 130, h - 126, 110);
        Place("qr", left + (Rail - size) / 2, mid - 52 - size / 2, size, size);
        Place("copy", left + 18, mid + size / 2 + 12, Rail - 36, 44);
        Place("pin", left + 18, mid + size / 2 + 65, 80, 36);
        Place("audio", 12, h - 56, 118, 44);
        Place("freeze", 135, h - 56, 112, 44);
        Place("share", w - 174, h - 56, 156, 44);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = colors;
        int w = ClientSize.Width, h = ClientSize.Height, left = w - Px(Rail);
        using var wash = new SolidBrush(p.Wash);
        using var line = new Pen(p.Line, Unit);
        g.FillRectangle(wash, left, Px(64), w - left, h - Px(64));
        g.FillRectangle(wash, 0, h - Px(68), w, Px(68));
        g.DrawLine(line, left, Px(64), left, h - Px(68));
        g.DrawLine(line, 0, Px(64), w, Px(64));
        g.DrawLine(line, 0, h - Px(68), w, h - Px(68));
        void Label(string text, int x, int center, float size, Color color, string face = "Segoe UI")
        {
            using var font = new Font(face, size * Unit, GraphicsUnit.Pixel);
            TextRenderer.DrawText(g, text, font, new Rectangle(x, center - Px(16), w - x, Px(32)), color,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
        }
        const string bold = "Segoe UI Semibold";
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (p == Palette.Dark) g.FillEllipse(Brushes.White, Px(15), Px(14), Px(36), Px(36));
        g.DrawImage(logo, Px(20), Px(19), Px(26), Px(26));
        Label("ScreenTask", Px(56), Px(32), 18, p.Ink, bold);
        Color state = live && !frozen ? p.Live : p.Quiet;
        using var dot = new SolidBrush(state);
        g.FillEllipse(dot, w - Px(340), Px(28), Px(8), Px(8));
        Label(!live ? "Ready" : frozen ? "Frozen" : "Live", w - Px(325), Px(32), 14, state, bold);
        if (live) Label((DateTime.UtcNow - started).ToString(@"hh\:mm\:ss"), w - Px(259), Px(33), 15, p.Quiet, "Consolas");

        var preview = new Rectangle(Px(20), Px(84), left - Px(40), h - Px(228));
        int width = Math.Min(preview.Width, preview.Height * 16 / 9);
        int height = width * 9 / 16;
        var rect = new Rectangle(preview.X + (preview.Width - width) / 2, preview.Y + (preview.Height - height) / 2, width, height);
        using var clip = new GraphicsPath();
        clip.AddRoundedRectangle(rect, new Size(Px(10), Px(10)));
        var saved = g.Save();
        g.SetClip(clip, CombineMode.Intersect);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(slides[alternate ? 1 : 0], rect);
        if (frozen)
        {
            g.FillRectangle(Brushes.MidnightBlue, rect.X + Px(12), rect.Y + Px(12), Px(156), Px(30));
            Label("Viewer image frozen", rect.X + Px(22), rect.Y + Px(27), 13, Color.White, bold);
        }
        g.Restore(saved);
        Label("\uE7F4", Px(21), h - Px(106), 22, p.Ink, "Segoe MDL2 Assets");
        Label(alternate ? "Slides window" : "Display 1", Px(56), h - Px(117), 15, p.Ink, bold);
        Label("1920 × 1080  ·  30 fps", Px(56), h - Px(96), 13, p.Quiet);
        var qrBox = buttons["qr"].Bounds;
        int x = left + Px(19);
        Label("Invite viewers", x, qrBox.Top - Px(27), 18, p.Ink, bold);
        Label("Join on the same Wi-Fi", x, qrBox.Bottom + Px(17), 13, p.Quiet);
        Label(Address, x, qrBox.Bottom + Px(40), 16, p.Ink, "Consolas");
        Label(pin ? "4 8 2 6" : "Open access", w - Px(pin ? 94 : 110), buttons["pin"].Top + Px(18), pin ? 18 : 14, p.Ink, bold);
    }


    private void ShowOptions(string anchor, params (string Label, Action Click)[] items)
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, BackColor = colors.Paper, ForeColor = colors.Ink };
        foreach (var item in items)
            menu.Items.Add(item.Label, null, (_, _) => { item.Click(); RefreshState(); });
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        var tile = buttons[anchor];
        menu.Show(tile, new Point(0, tile.Height));
    }

    private void Sources() => ShowOptions("source", ("Display 1", () => alternate = false), ("Slides window", () => alternate = true));

    private void Settings() => ShowOptions("settings",
        (pin ? "Turn off PIN" : "Require PIN", () => pin = !pin),
        (audio ? "Turn off audio" : "Turn on audio", () => audio = !audio),
        ("About this prototype", () => MessageBox.Show(this,
            "This preview uses sample data. It does not capture your screen, record audio or start a server.",
            "ScreenTask  ·  Broadcast 01")));

    private void Viewers()
    {
        if (guests.Count == 0)
        {
            MessageBox.Show(this, "No viewers connected.", "Connected viewers");
            return;
        }
        ShowOptions("viewers", guests.Select(guest =>
            ($"Disconnect {guest}", (Action)(() => guests.Remove(guest)))).ToArray());
    }

    private void Enlarge()
    {
        using var dialog = new Form
        {
            Text = "Sample QR code  ·  No network connection",
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(Px(375), Px(375)),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false,
            BackgroundImage = qr, BackgroundImageLayout = ImageLayout.Zoom
        };
        dialog.ShowDialog(this);
    }

    internal void Verify(string directory)
    {
        void Check(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException(name);
        }
        void Capture(string name)
        {
            foreach (var tile in buttons.Values)
            {
                Check(ClientRectangle.Contains(tile.Bounds), $"{tile.Name} {tile.Bounds} outside window {ClientRectangle}");
                Check(!buttons.Values.Any(other => other != tile && tile.Bounds.IntersectsWith(other.Bounds)),
                    tile.Name + " overlaps another control");
            }
            using var picture = new Bitmap(Width, Height);
            DrawToBitmap(picture, new Rectangle(Point.Empty, Size));
            picture.Save(Path.Combine(directory, name + ".png"));
        }
        Capture("Broadcast");
        buttons["freeze"].PerformClick();
        Check(frozen && buttons["freeze"].Text == "Resume", "Freeze");
        buttons["theme"].PerformClick();
        buttons["audio"].PerformClick();
        buttons["pin"].PerformClick();
        Check(audio && !pin && colors == Palette.Dark, "Theme and toggles");
        ClientSize = new Size(Px(710), Px(488));
        Capture("Broadcast-dark");
        buttons["share"].PerformClick();
        Check(!live && !frozen && !buttons["freeze"].Enabled && guests.Count == 0, "Stop");
        buttons["share"].PerformClick();
        Check(live && buttons["freeze"].Enabled && guests.Count == 3, "Restart");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            tips.Dispose();
            logo.Dispose();
            qr.Dispose();
            foreach (var slide in slides) slide.Dispose();
        }
        base.Dispose(disposing);
    }
}
