using ScreenTask.Localization;
using ScreenTask.UI;
using static ScreenTask.Localization.LocalizationService;

namespace ScreenTask;

public partial class frmMain
{
    private readonly Panel _header = new() { Name = "workspaceHeader" };
    private readonly Panel _preferences = new() { Name = "preferences", AutoScroll = true };
    private readonly ContextMenuStrip _overflow = new();
    private readonly Tile _back = new() { Name = "back" };
    private readonly Tile _pickSource = new() { Name = "chooseSource", Kind = Style.Outline };
    private readonly Tile _testShortcut = new() { Name = "audioSetup", Kind = Style.Outline };
    private readonly Tile _appearance = new() { Name = "appearanceTheme", Kind = Style.Outline };
    private readonly Label _heading = Line("", 14, true);
    private readonly ProgressBar _testLevel = new() { Name = "testLevel", Visible = false };
    private readonly Label _portTitle = Line("", 10);
    private readonly Label _accessHint = Line("", 10);
    private readonly Label _stats = Line("", 10);
    private readonly Label _about = Line("", 11);
    private readonly Label[] _summaryNames = [Line("", 10), Line("", 10), Line("", 10)];
    private readonly Label[] _summaryValues = [Line("", 10, true), Line("", 10, true), Line("", 10, true)];

    private enum Category { General, Appearance, Video, Audio, Network, Access, Diagnostics, About }
    private Category _category;
    private readonly Dictionary<Category, Tile> _links = [];
    private readonly Dictionary<Category, WorkspaceSection> _sections = [];
    private readonly WorkspaceSection _screenCard = new() { Name = "screenCard" };
    private bool _studioReady;

    private void InitializeStudio()
    {
        Controls.AddRange([_header, _footer]);
        _header.Controls.AddRange([_logo, _brand, _state, _elapsed, _viewerCount, _theme, _settings, _menu]);
        _header.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, _header.ClientRectangle,
            Theme.Line, 0, ButtonBorderStyle.None, Theme.Line, 0, ButtonBorderStyle.None,
            Theme.Line, 0, ButtonBorderStyle.None, Theme.Line, 1, ButtonBorderStyle.Solid);
        _header.Resize += (_, _) => _header.Invalidate();
        _header.BringToFront();
        _footer.BringToFront();
        _rail.Controls.AddRange(_summaryNames);
        _rail.Controls.AddRange(_summaryValues);
        _summaryNames[0].Text = Get(StringKeys.StudioScreen);
        _summaryNames[1].Text = Get(StringKeys.StudioAudio);
        _summaryNames[2].Text = Get(StringKeys.StudioPointer);
        foreach (var value in _summaryValues) value.TextAlign = ContentAlignment.MiddleRight;
        // Source names stay left-to-right, so their punctuation keeps its order in Arabic.
        if (RightToLeft == RightToLeft.Yes) _summaryValues[0].TextAlign = ContentAlignment.MiddleLeft;
        _summaryValues[0].RightToLeft = RightToLeft.No;
        _rail.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Line);
            foreach (var value in _summaryValues)
                if (value.Visible) e.Graphics.DrawLine(pen, LogicalToDeviceUnits(16), value.Bottom,
                    _rail.Width - LogicalToDeviceUnits(16), value.Bottom);
        };
        _rail.Resize += (_, _) => _rail.Invalidate();
        _logo.Image?.Dispose();
        _logo.Image = null;
        _logo.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.ScaleTransform(_logo.Width / 32f, _logo.Height / 32f);
            using var blue = new SolidBrush(Palette.Light.Action);
            using var pen = new Pen(Color.White, 2);
            g.FillRoundedRectangle(blue, new Rectangle(0, 0, 32, 32), new Size(16, 16));
            g.DrawRoundedRectangle(pen, new Rectangle(6, 7, 20, 14), new Size(5, 5));
            g.DrawLine(pen, 16, 21, 16, 25);
            g.DrawLine(pen, 12, 25, 20, 25);
            g.DrawLines(pen, new Point[] { new(12, 16), new(16, 12), new(20, 16) });
        };
        _brand.Cursor = _logo.Cursor = Cursors.Hand;
        _brand.Click += (_, _) => GoHome();
        _logo.Click += (_, _) => GoHome();
        _back.Glyph = RightToLeft == RightToLeft.Yes ? "\uE72A" : "\uE72B";
        _back.AccessibleName = Get(StringKeys.ShareHome);
        toolTipMain.SetToolTip(_back, _back.AccessibleName);
        _back.Click += (_, _) => GoHome();
        Controls.AddRange([_back, _heading]);
        _pickSource.Text = Get(StringKeys.StudioSwitch);
        _pickSource.Click += (_, _) => ShowVisualSourcePicker();
        _testShortcut.Text = Get(StringKeys.BtnTestMic);
        _testShortcut.Click += (_, _) => Navigate(Category.Audio);
        _appearance.Click += (_, _) => _theme.PerformClick();
        ((Tile)btnReportIssue).Caption = Get(StringKeys.StudioFeedback);
        _portTitle.Text = Get(StringKeys.StudioPort);
        cbCaptureMouse.Text = Get(StringKeys.StudioMouse);
        cbAudio.Text = Get(StringKeys.StudioStream);
        cbPrivate.Text = Get(StringKeys.StudioPin);
        lblAdapter.Text = Get(StringKeys.StudioAdapter);
        lblAudioDevice.Text = Get(StringKeys.StudioDevice);
        _about.Text = $"ScreenTask {Constants.AppVersion}\r\n© Eslam Hamouda   ·   GPLv3";
        tableSettings.Visible = false;
        tabSettings.Padding = tabViewers.Padding = Padding.Empty;
        tabSettings.AutoScroll = tabViewers.AutoScroll = false;
        tabSettings.Controls.Add(_preferences);
        _options.Controls.Add(_screenCard);
        _accessHint.Name = "accessHint";
        _accessHint.TextAlign = ContentAlignment.TopLeft;
        _screenCard.Text = Get(StringKeys.StudioScreen);
        AddFields(_screenCard, comboScreens, btnRefreshScreens, cbCaptureMouse, _pickSource);
        string[] keys = [StringKeys.StudioGeneral, StringKeys.StudioLook, StringKeys.StudioVideo,
            StringKeys.StudioAudio, StringKeys.StudioNetwork, StringKeys.StudioAccess, StringKeys.StudioLogs, StringKeys.StudioAbout];
        string[] icons = ["\uE713", "\uE790", "\uE7F4", "\uE720", "\uE701", "\uE72E", "\uE9D9", "\uE946"];
        foreach (var category in Enum.GetValues<Category>())
        {
            var button = new Tile
            {
                Name = "nav" + category,
                Glyph = icons[(int)category],
                Text = Get(keys[(int)category]),
                Font = new Font("Segoe UI", 10),
                AlignStart = true
            };
            _links.Add(category, button);
            tabSettings.Controls.Add(button);
            button.Click += (_, _) => Navigate(category);
            var card = new WorkspaceSection { Name = "section" + category, Text = button.Text };
            _sections.Add(category, card);
            _preferences.Controls.Add(card);
        }
        AddFields(_sections[Category.General], lblLanguageDesc, comboLanguage, lblLanguageRestartHint,
            cbAutoStart, cbMiniStart, cbCloseToTray);
        AddFields(_sections[Category.Appearance], _appearance);
        AddFields(_sections[Category.Video], lblFpsDesc, comboFps, lblQualityDesc, panelQualityRow);
        AddFields(_sections[Category.Audio], cbAudio, lblAudioDevice, comboAudioDevices, btnRefreshAudio,
            _testShortcut, pbAudioMeter, lblAudioMeterText, lblAudioDiagInfo, comboTestMic, _testLevel, btnTestMic, btnTestSpeaker);
        AddFields(_sections[Category.Network], lblAdapter, comboIPs, btnRefreshIPs, _portTitle, numPort,
            lblFirewallDesc, btnFirewallRule);
        AddFields(_sections[Category.Access], cbPrivate, _accessHint, txtPassword, btnGenPin, btnCopyPin);
        AddFields(_sections[Category.Diagnostics], _stats, txtLog, btnCopyLog, btnClearLog);
        AddFields(_sections[Category.About], _about, btnReportIssue);
        foreach (var item in new[] { menuHelpWebsite, menuHelpGitHub, menuHelpCheckUpdates })
        {
            var link = new Tile { Text = (item.Text ?? "").Replace("&", ""), Kind = Style.Outline };
            link.Click += (_, _) => item.PerformClick();
            AddFields(_sections[Category.About], link);
        }
        foreach (var card in _sections.Values.Append(_screenCard))
        {
            card.Padding = new Padding(LogicalToDeviceUnits(15));
            card.Font = new Font("Segoe UI Semibold", 10);
        }
        foreach (var combo in new[] { comboAudioDevices, comboScreens, comboIPs, comboTestMic })
            combo.DropDown += (_, _) => combo.DropDownWidth = Math.Min(Screen.FromControl(combo).WorkingArea.Width,
                Math.Max(combo.Width, combo.Items.Cast<object>().Select(item =>
                    TextRenderer.MeasureText(item.ToString(), combo.Font).Width + LogicalToDeviceUnits(34)).DefaultIfEmpty().Max()));
        cbCaptureMouse.CheckedChanged += (_, _) => RefreshWorkspace();
        Disposed += (_, _) => _overflow.Dispose();
        _studioReady = true;
        InitializeAudience();
        ArrangeStudio();
    }

    private static void AddFields(Control card, params Control[] fields)
    {
        foreach (var field in fields)
        {
            field.Dock = DockStyle.None;
            field.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            field.MinimumSize = Size.Empty;
            field.AutoSize = false;
            field.TabIndex = card.Controls.Count;
            field.Font = new Font("Segoe UI", 10);
            card.Controls.Add(field);
        }
    }

    private void GoHome()
    {
        if (_editingOptions) ToggleOptions();
        SelectTab(0);
    }

    private void Navigate(Category category)
    {
        RestoreActivePin();
        _category = category;
        _preferences.AutoScrollPosition = Point.Empty;
        SelectTab(2);
        ArrangeStudio();
        _links[category].Focus();
    }

    private void ShowOverflow()
    {
        UpdateMenuStripState();
        while (_overflow.Items.Count > 0) _overflow.Items[0].Dispose();
        foreach (ToolStripMenuItem menu in menuStripMain.Items.OfType<ToolStripMenuItem>())
        {
            if (menu.DropDownItems.Count == 0) continue;
            var parent = new ToolStripMenuItem(menu.Text);
            foreach (ToolStripItem source in menu.DropDownItems)
            {
                if (source is ToolStripSeparator) parent.DropDownItems.Add(new ToolStripSeparator());
                else if (source is ToolStripMenuItem command)
                    parent.DropDownItems.Add(new ToolStripMenuItem(command.Text, null, (_, _) => command.PerformClick())
                    {
                        Enabled = command.Enabled,
                        Checked = command.Checked,
                        ShortcutKeyDisplayString = command.ShortcutKeys == Keys.None
                            ? "" : new KeysConverter().ConvertToString(command.ShortcutKeys)
                    });
            }
            _overflow.Items.Add(parent);
        }
        _overflow.Items.Add(new ToolStripSeparator());
        _overflow.Items.Add(Get(StringKeys.StudioLogs), null, (_, _) => Navigate(Category.Diagnostics));
        _overflow.Items.Add(Get(StringKeys.StudioFeedback), null, (_, _) => ShowFeedbackDialog(FeedbackType.BugReport));
        WorkspaceStyle.Menu(_overflow, Theme);
        bool rtl = RightToLeft == RightToLeft.Yes;
        _overflow.RightToLeft = RightToLeft;
        // Open toward the center of the window.
        var anchor = _menu.RectangleToScreen(_menu.ClientRectangle);
        _overflow.Show(new Point(rtl ? anchor.Left : anchor.Right, anchor.Bottom),
            rtl ? ToolStripDropDownDirection.BelowRight : ToolStripDropDownDirection.BelowLeft);
    }

    private void ArrangeStudio()
    {
        if (!_studioReady || Disposing || IsDisposed) return;
        int D(int n) => LogicalToDeviceUnits(n);
        int w = Math.Max(700, ClientSize.Width * 96 / DeviceDpi);
        int h = Math.Max(270, _pageHost.Height * 96 / DeviceDpi);
        bool compact = _editingOptions;
        int inset = 14;
        void At(Control field, int x, int y, int width, int height = 34)
        {
            var parent = field.Parent!;
            if (RightToLeft == RightToLeft.Yes) x = parent.ClientSize.Width * 96 / DeviceDpi - x - width;
            int scroll = parent is ScrollableControl sc ? sc.AutoScrollPosition.Y : 0;
            field.SetBounds(D(x), D(y) + scroll, D(Math.Max(1, width)), D(height));
        }
        _back.SetBounds(D(14), D(65), D(38), D(36));
        _heading.SetBounds(D(60), D(62), D(w - 276), D(42));
        _heading.Text = SelectedTabIndex switch
        {
            1 => Get(StringKeys.StudioViewers),
            2 => Get(StringKeys.StudioSettings),
            _ => Get(StringKeys.StudioShare)
        };
        _back.Visible = _heading.Visible = compact || SelectedTabIndex != 0;
        At(_preferences, 182, 0, w - 182, h);
        _preferences.AutoScrollMinSize = new Size(0, D(_category switch
        {
            Category.Audio => 335,
            Category.Network => 330,
            _ => 330
        }));
        foreach (var (section, link) in _links)
        {
            At(link, 10, 10 + (int)section * 39, 168, 36);
            link.Kind = section == _category ? Style.Selected : Style.Plain;
            link.Invalidate();
        }
        foreach (var (section, card) in _sections)
        {
            bool shared = compact && section is Category.Network or Category.Audio or Category.Access;
            Control host = shared ? _options : _preferences;
            if (card.Parent != host) host.Controls.Add(card);
            card.Visible = shared || _category == section;
            if (!shared) At(card, 8, 10, w - 224, Math.Max(h, _preferences.AutoScrollMinSize.Height * 96 / DeviceDpi) - 24);
        }
        At(_options, 0, 0, w, h);
        _options.AutoScrollMinSize = new Size(0, D(332));
        // Do not measure ClientSize: it can still include a scroll bar from the previous layout.
        int half = (w - (h < 332 ? 17 : 0) - 42) / 2;
        At(_screenCard, inset, 8, half, 159);
        if (compact)
        {
            At(_sections[Category.Audio], half + 28, 8, half, 159);
            At(_sections[Category.Network], inset, 175, half, 151);
            At(_sections[Category.Access], half + 28, 175, half, 151);
        }
        int full = w - 256, span = compact ? half - 32 : full;
        At(comboScreens, 16, 44, half - 78);
        At(btnRefreshScreens, half - 55, 39, 39);
        At(cbCaptureMouse, 16, 73, half - 32);
        At(_pickSource, 16, 110, half - 32, 38);
        At(cbAudio, 16, 30, span);
        At(comboAudioDevices, 16, 68, span - 48);
        At(btnRefreshAudio, span - 24, 63, 40);
        At(_testShortcut, 16, 103, span, 34);
        _testShortcut.Visible = compact;
        lblAudioDevice.Visible = false;
        comboAudioDevices.AccessibleName = Get(StringKeys.StudioDevice);
        At(pbAudioMeter, 16, compact ? 143 : 102, span, 9);
        At(lblAudioMeterText, 16, 113, span, 23);
        At(lblAudioDiagInfo, 16, 136, span, 44);
        At(comboTestMic, 16, 182, span);
        At(_testLevel, 16, 212, span, 7);
        At(btnTestMic, 16, 224, span, 38);
        At(btnTestSpeaker, 16, 268, span, 38);
        foreach (var field in new Control[] { lblAudioDiagInfo, comboTestMic, btnTestMic, btnTestSpeaker, lblFirewallDesc, btnFirewallRule })
            field.Visible = !compact;
        At(lblAdapter, 16, 32, span, 26);
        At(comboIPs, 16, 63, span - 48);
        At(btnRefreshIPs, span - 24, 58, 40);
        At(_portTitle, 16, 99, span - 116);
        At(numPort, span - 90, 103, 106);
        At(lblFirewallDesc, 16, 150, span, 86);
        At(btnFirewallRule, 16, 244, span, 44);
        At(cbPrivate, 16, 30, span);
        At(_accessHint, 16, 66, span, 76);
        At(txtPassword, 16, 66, span, 26);
        At(btnGenPin, 16, 102, span / 2 - 4, 38);
        At(btnCopyPin, 20 + span / 2, 102, span / 2 - 4, 38);
        At(lblLanguageDesc, 16, 48, full, 25);
        At(comboLanguage, 16, 77, full);
        At(lblLanguageRestartHint, 16, 110, full, 45);
        At(cbAutoStart, 16, 161, full, 43);
        At(cbMiniStart, 16, 205, full, 40);
        At(cbCloseToTray, 16, 246, full, 46);
        At(_appearance, 16, 55, full, 42);
        At(lblFpsDesc, 16, 45, full);
        At(comboFps, 16, 83, full);
        At(lblQualityDesc, 16, 132, full);
        At(panelQualityRow, 16, 175, full, 60);
        At(_stats, 16, 42, full);
        int logHeight = Math.Max(h, 330) - 172;
        At(txtLog, 16, 82, full, logHeight);
        At(btnCopyLog, 16, logHeight + 93, full / 2 - 5, 38);
        At(btnClearLog, full / 2 + 21, logHeight + 93, full / 2 - 5, 38);
        At(_about, 16, 38, full, 64);
        int y = 108;
        foreach (Control field in _sections[Category.About].Controls)
        {
            if (field == _about) continue;
            At(field, 16, y, full, 38);
            y += 46;
        }
        ArrangeAudience();
    }
}
