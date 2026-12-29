using ScreenTask.Localization;
using ScreenTask.UI;
using static ScreenTask.Localization.LocalizationService;

namespace ScreenTask;

public partial class frmMain
{
    private readonly Panel _pageHost = new();
    private readonly Panel _rail = new() { Name = "invitation" };
    private readonly Panel _footer = new();
    private readonly Panel _options = new() { Name = "broadcastOptions", AutoScroll = true, Visible = false };
    private readonly PictureBox _logo = new() { SizeMode = PictureBoxSizeMode.Zoom };
    private readonly Label _brand = Line("ScreenTask", 13, true);
    private readonly Label _state = Line("", 10, true);
    private readonly Label _elapsed = Line("", 10);
    private readonly Label _source = Line("", 10, true);
    private readonly Label _format = Line("", 9);
    private readonly Label _localOnly = Line("", 10);
    private readonly Label _localIcon = new() { Font = new Font("Segoe MDL2 Assets", 30), Text = "\uE7F4", TextAlign = ContentAlignment.MiddleCenter };
    private readonly Label _invite = Line("", 12, true);
    private readonly Label _address = Line("", 10, true);
    private readonly Label _hint = Line("", 9);
    private readonly Label _pin = Line("", 11, true);
    private readonly Tile _viewerCount = new() { Name = "viewerCount", Kind = Style.Outline };
    private readonly Tile _theme = new() { Name = "theme" };
    private readonly Tile _settings = new() { Name = "settings" };
    private readonly Tile _menu = new() { Name = "menu" };
    private readonly Tile _configure = new() { Name = "configure" };
    private readonly Tile _privacy = new() { Name = "privacy", Kind = Style.Outline };
    private bool _showMenu;
    private bool _editingOptions;
    private Palette Theme => _currentSettings.DarkMode ? Palette.Dark : Palette.Light;

    private static Label Line(string text, float size, bool bold = false) => new()
    {
        Text = text,
        AutoEllipsis = true,
        UseMnemonic = false,
        TextAlign = ContentAlignment.MiddleLeft,
        Font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size)
    };

    private void FitViewerHeadings()
    {
        int remaining = lvViewers.ClientSize.Width;
        foreach (ColumnHeader column in lvViewers.Columns)
        {
            int width = TextRenderer.MeasureText(column.Text, lvViewers.Font).Width + lvViewers.LogicalToDeviceUnits(12);
            int target = Math.Max(width, column == colAudio ? remaining : column.Width);
            if (column.Width != target) column.Width = target;
            remaining -= target;
        }
    }

    private void InitializeWorkspace()
    {
        SuspendLayout();
        lvViewers.OwnerDraw = true;
        lvViewers.DrawItem += (_, e) => e.DrawDefault = true;
        lvViewers.DrawSubItem += (_, e) => e.DrawDefault = true;
        lvViewers.DrawColumnHeader += (_, e) =>
        {
            if (SystemInformation.HighContrast)
            {
                e.DrawDefault = true;
                return;
            }
            using var paper = new SolidBrush(Theme.Paper);
            e.Graphics.FillRectangle(paper, e.Bounds);
            var bounds = Rectangle.Inflate(e.Bounds, -lvViewers.LogicalToDeviceUnits(5), 0);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            if (lvViewers.RightToLeftLayout) flags |= TextFormatFlags.RightToLeft | TextFormatFlags.Right;
            TextRenderer.DrawText(e.Graphics, e.Header?.Text, lvViewers.Font, bounds, Theme.Ink, flags);
        };
        lvViewers.DpiChangedAfterParent += (_, _) => FitViewerHeadings();
        lvViewers.Resize += (_, _) => FitViewerHeadings();
        tabControlMain.Dock = DockStyle.None;
        Controls.Add(_pageHost);
        _pageHost.BringToFront();
        _pageHost.Controls.Add(tabControlMain);
        tabBroadcast.UseVisualStyleBackColor = false;
        tabBroadcast.Padding = Padding.Empty;
        tabBroadcast.Controls.AddRange([_logo, _brand, _state, _elapsed, _viewerCount, _theme, _settings, _menu,
            monitorPreview, _source, _format, btnSwitchSource, btnPopout, _rail, _footer, _options]);
        _rail.Controls.AddRange([_localIcon, _localOnly, _invite, picPairingQr, _hint, _address, btnCopyUrl, _privacy, _pin]);
        _footer.Controls.AddRange([btnQuickMute, btnFreeze, _configure, btnStartServer]);
        _options.Controls.AddRange([lblSource, comboScreens, btnRefreshScreens, cbCaptureMouse,
            lblAudioDevice, comboAudioDevices, btnRefreshAudio, cbAudio, pbAudioMeter, lblAudioMeterText,
            lblAdapter, comboIPs, numPort, btnRefreshIPs, lblUrl, txtURL, btnLaunch, cbPrivate,
            txtPassword, btnGenPin, btnCopyPin]);
        foreach (var parent in new Control[] { tabBroadcast, _rail, _footer, _options })
        {
            int order = 0;
            foreach (Control child in parent.Controls)
            {
                child.Dock = DockStyle.None;
                child.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                child.MinimumSize = Size.Empty;
                child.AutoSize = false;
                child.TabIndex = order++;
                if (child is Tile && parent != _options)
                {
                    child.Font = new Font("Segoe UI Semibold", 10);
                    child.BackColor = parent.BackColor;
                }
            }
        }
        _address.RightToLeft = _elapsed.RightToLeft = _pin.RightToLeft = RightToLeft.No;
        _elapsed.Font = new Font("Consolas", 10);
        using var icon = Icon?.ToBitmap() ?? SystemIcons.Application.ToBitmap();
        _logo.Image = new Bitmap(icon);
        _logo.Disposed += (_, _) => _logo.Image?.Dispose();
        _format.RightToLeft = RightToLeft.No;
        _brand.RightToLeft = RightToLeft.No;
        if (RightToLeft == RightToLeft.Yes) _brand.TextAlign = ContentAlignment.MiddleRight;
        _source.RightToLeft = RightToLeft.No;
        _hint.Text = Get(StringKeys.ShareJoin);
        _localOnly.Name = "localPreviewHint";
        _localOnly.Text = Get(StringKeys.ShareLocal);
        _localOnly.TextAlign = ContentAlignment.MiddleCenter;
        _localIcon.AccessibleRole = AccessibleRole.None;
        _address.Name = "viewerAddress";
        InitializeLocalPreview();
        picPairingQr.BorderStyle = BorderStyle.None;
        picPairingQr.AccessibleName = Get(StringKeys.TooltipQrEnlarge);
        monitorPreview.SourceTitleLabel.Visible = monitorPreview.LiveBadgeLabel.Visible = false;
        monitorPreview.AudioInfoLabel.Visible = monitorPreview.FpsLabel.Visible = false;

        _viewerCount.Click += (_, _) => SelectTab(1);
        _settings.Click += (_, _) => SelectTab(2);
        _menu.Click += (_, _) => { _showMenu = !_showMenu; LayoutPages(); };
        _theme.Click += (_, _) =>
        {
            _currentSettings.DarkMode = !_currentSettings.DarkMode;
            ApplyWorkspaceTheme();
            RefreshWorkspace();
            SaveSettings();
        };
        _configure.Click += (_, _) => ToggleOptions();
        _privacy.Click += (_, _) => cbPrivate.Checked = !cbPrivate.Checked;
        _pin.Click += (_, _) => { if (cbPrivate.Checked) btnCopyPin_Click(this, EventArgs.Empty); };
        _address.Click += btnLaunch_Click;
        _pin.Name = "sessionPin";
        _address.Cursor = Cursors.Hand;
        ClientSizeChanged += (_, _) => LayoutPages();
        tabControlMain.SelectedIndexChanged += (_, _) => LayoutPages();
        tabBroadcast.SizeChanged += (_, _) => LayoutWorkspace();
        Shown += (_, _) => LayoutPages();
        DpiChanged += (_, _) => BeginInvoke(UpdateWorkspaceScale);
        txtURL.TextChanged += (_, _) => RefreshWorkspace();
        txtPassword.TextChanged += (_, _) => RefreshWorkspace();
        cbPrivate.CheckedChanged += (_, _) => RefreshWorkspace();
        cbAudio.CheckedChanged += (_, _) => RefreshWorkspace();
        btnCopyPin.TextChanged += (_, _) => RefreshWorkspace();
        btnCopyUrl.TextChanged += (_, _) => RefreshWorkspace();
        btnStartServer.EnabledChanged += (_, _) => RefreshWorkspace();
        btnStartServer.TextChanged += (_, _) => RefreshWorkspace();
        tabViewers.TextChanged += (_, _) => RefreshWorkspace();
        _rail.Paint += (_, e) =>
        {
            using var line = new Pen(Theme.Line);
            int x = RightToLeft == RightToLeft.Yes ? _rail.Width - 1 : 0;
            e.Graphics.DrawLine(line, x, 0, x, _rail.Height);
        };
        _footer.Paint += (_, e) => { using var line = new Pen(Theme.Line); e.Graphics.DrawLine(line, 0, 0, _footer.Width, 0); };
        UpdateWorkspaceScale();
        var area = Screen.FromControl(this).WorkingArea;
        ClientSize = new Size(Math.Min(LogicalToDeviceUnits(930), area.Width - 36),
            Math.Min(LogicalToDeviceUnits(586), area.Height - LogicalToDeviceUnits(70)));
        ResumeLayout(true);
        ApplyWorkspaceTheme();
        RefreshWorkspace();
        LayoutPages();
    }

    private void UpdateWorkspaceScale()
    {
        if (Disposing || IsDisposed) return;
        MinimumSize = SizeFromClientSize(new Size(LogicalToDeviceUnits(740), LogicalToDeviceUnits(510)));
        tabSettings.AutoScrollMinSize = new Size(0, LogicalToDeviceUnits(530));
        tabViewers.AutoScrollMinSize = new Size(0, LogicalToDeviceUnits(395));
        LayoutPages();
    }

    private void ToggleOptions()
    {
        if (_editingOptions) RestoreActivePin();
        _editingOptions = !_editingOptions;
        _options.Visible = _editingOptions;
        _options.BringToFront();
        if (_editingOptions) _options.AutoScrollPosition = Point.Empty;
        LayoutWorkspace();
        RefreshWorkspace();
        if (_editingOptions) comboScreens.Focus();
        else _configure.Focus();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && (comboScreens.DroppedDown || comboAudioDevices.DroppedDown ||
            comboIPs.DroppedDown || comboFps.DroppedDown || comboLanguage.DroppedDown))
            return base.ProcessCmdKey(ref msg, keyData);
        if (keyData == Keys.Escape && SelectedTabIndex != 0)
        {
            SelectTab(0);
            return true;
        }
        if (keyData == Keys.Escape && SelectedTabIndex == 0 && (_editingOptions || _isExpandedPreview))
        {
            if (_editingOptions) ToggleOptions();
            else ToggleExpandPreview();
            return true;
        }
        if (keyData == Keys.F10)
        {
            _showMenu = true;
            LayoutPages();
            menuStripMain.Focus();
            menuFile.Select();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // Retain native tab navigation and shortcuts on the secondary pages.
    private void LayoutPages()
    {
        if (IsDisposed || Disposing || ClientSize.Width < 1) return;
        bool home = SelectedTabIndex == 0;
        tabControlMain.TabStop = !home;
        menuStripMain.Visible = statusStripMain.Visible = !home || _showMenu;
        int top = !home || _showMenu ? menuStripMain.Height : 0;
        int bottom = !home || _showMenu ? statusStripMain.Height : 0;
        _pageHost.SetBounds(0, top, ClientSize.Width, Math.Max(1, ClientSize.Height - top - bottom));
        var area = _pageHost.ClientRectangle;
        if (home)
        {
            var page = tabControlMain.DisplayRectangle;
            area = new Rectangle(-page.Left, -page.Top, area.Width + 2 * page.Left, area.Height + page.Top + page.Left);
        }
        tabControlMain.Bounds = area;
        LayoutWorkspace();
    }

    private void LayoutWorkspace()
    {
        if (IsDisposed || Disposing || tabBroadcast.Width < 300) return;
        int D(int n) => LogicalToDeviceUnits(n);
        int w = tabBroadcast.Width * 96 / DeviceDpi, h = tabBroadcast.Height * 96 / DeviceDpi;
        int rail = _isExpandedPreview ? 0 : Math.Clamp(w * 31 / 100, 230, 320);
        int left = w - rail;
        void Place(Control c, int x, int y, int width, int height = 40)
        {
            int offset = c.Parent == _options ? _options.AutoScrollPosition.Y : 0;
            if (RightToLeft == RightToLeft.Yes && c.Parent is { } parent)
                x = parent.ClientSize.Width * 96 / DeviceDpi - x - width;
            c.SetBounds(D(x), D(y) + offset, D(Math.Max(width, 1)), D(Math.Max(height, 1)));
        }
        Place(_logo, 18, 18, 26, 26);
        Place(_brand, 54, 9, 136, 44);
        Place(_state, w - 448, 10, 117);
        Place(_elapsed, w - 330, 10, 84);
        Place(_viewerCount, w - 240, 10, 68);
        Place(_theme, w - 162, 10, 44);
        Place(_settings, w - 112, 10, 44);
        Place(_menu, w - 62, 10, 44);
        Place(_footer, 0, h - 64, w, 64);
        Place(btnQuickMute, 12, 10, 136, 44);
        Place(btnFreeze, 154, 10, 145, 44);
        Place(_configure, 309, 10, Math.Min(235, w - 548), 44);
        Place(btnStartServer, w - 226, 10, 208, 44);
        _rail.Visible = !_isExpandedPreview && !_editingOptions;
        foreach (var control in new Control[] { monitorPreview, _source, _format, btnSwitchSource, btnPopout })
            control.Visible = !_editingOptions;
        Place(monitorPreview, 18, 74, left - 36, h - 214);
        Place(_source, 20, h - 128, left - 225, 25);
        Place(_format, 20, h - 103, left - 225, 23);
        Place(btnPopout, left - 194, h - 122, 44);
        Place(btnSwitchSource, left - 144, h - 122, 126);
        if (!_isExpandedPreview)
        {
            Place(_rail, left, 60, rail, h - 124);
            int size = Math.Clamp(h - 356, 72, rail - 60);
            int y = Math.Max(4, (h - 124 - size - 224) / 2);
            bool inviting = InvitationAvailable;
            int top = Math.Max(4, (h - 124 - 180) / 2);
            Place(_localIcon, 16, inviting ? y + 46 : top, rail - 32, inviting ? size : 58);
            Place(_localOnly, 16, top + 100, rail - 32, 88);
            Place(_invite, 16, inviting ? y : top + 60, rail - 32, 36);
            Place(picPairingQr, (rail - size) / 2, y + 46, size, size);
            y += size + 52;
            Place(_hint, 16, y, rail - 32, 25);
            Place(_address, 16, y + 25, rail - 32, 26);
            Place(btnCopyUrl, 15, y + 59, rail - 30, 42);
            int privacyY = y + 111;
            Place(_privacy, 15, privacyY, 98, 38);
            Place(_pin, 119, privacyY, rail - 130, 38);
        }
        Place(_options, 0, 60, w, h - 124);
        int half = (w - 70) / 2, right = half + 42;
        Place(lblSource, 20, 14, half, 30);
        Place(comboScreens, 20, 50, half - 50);
        Place(btnRefreshScreens, half - 24, 46, 44, 34);
        Place(cbCaptureMouse, 20, 88, half, 38);
        Place(lblAudioDevice, 20, 144, half, 42);
        Place(comboAudioDevices, 20, 192, half - 50);
        Place(btnRefreshAudio, half - 24, 188, 44, 34);
        Place(cbAudio, 20, 230, half, 38);
        Place(lblAudioMeterText, 20, 274, half, 38);
        Place(pbAudioMeter, 20, 318, half, 12);
        Place(lblAdapter, right, 12, half, 34);
        Place(comboIPs, right, 50, half - 136);
        Place(numPort, right + half - 130, 50, 80);
        Place(btnRefreshIPs, right + half - 44, 46, 44, 34);
        Place(lblUrl, right, 96, half, 42);
        Place(txtURL, right, 146, half - 97);
        Place(btnLaunch, right + half - 90, 142, 90, 36);
        int privateY = InvitationAvailable ? 210 : 104;
        Place(cbPrivate, right, privateY, half);
        Place(txtPassword, right, privateY + 56, half - 194);
        Place(btnGenPin, right + half - 188, privateY + 52, 90, 36);
        Place(btnCopyPin, right + half - 92, privateY + 52, 92, 36);
    }

    internal Palette WorkspacePalette => Theme;

    private void ApplyWorkspaceTheme()
    {
        var p = Theme;
        ((WorkspaceTabs)tabControlMain).Colors = p;
        WorkspaceStyle.Apply(tabSettings, p);
        WorkspaceStyle.Apply(tabViewers, p);
        WorkspaceStyle.Menu(menuStripMain, p);
        WorkspaceStyle.Menu(statusStripMain, p);
        WorkspaceStyle.Menu(trayContextMenu, p);
        statusLabelCopyright.LinkColor = p.Action;
        statusLabelCopyright.ActiveLinkColor = p.Ink;
        statusLabelViewers.LinkColor = p.Action;
        lblFleetSummary.ForeColor = lblAnnouncementStatus.ForeColor = p.Quiet;
        lblAudioDiagInfo.ForeColor = lblFirewallDesc.ForeColor = p.Quiet;
        lblLanguageRestartHint.ForeColor = p.Action;
        tabControlMain.Invalidate();
        tabBroadcast.BackColor = _options.BackColor = p.Paper;
        _rail.BackColor = _footer.BackColor = p.Wash;
        foreach (Control parent in new Control[] { tabBroadcast, _rail, _footer, _options })
        {
            foreach (Control child in parent.Controls)
            {
                if (child is Tile tile) tile.Colors = p;
                if (child is ComboBox combo) combo.FlatStyle = FlatStyle.Flat;
                if (child is Label or CheckBox or Tile or TextBox or ComboBox or NumericUpDown)
                {
                    child.BackColor = child is TextBox or ComboBox or NumericUpDown ? p.Wash : parent.BackColor;
                    child.ForeColor = p.Ink;
                }
            }
        }
        WorkspaceStyle.FrameFields(_options);
        _localIcon.ForeColor = p.Action;
        _localOnly.ForeColor = p.Quiet;
        _elapsed.ForeColor = _format.ForeColor = _hint.ForeColor = p.Quiet;
        _logo.BackColor = Color.White;
        _brand.ForeColor = p.Ink;
        WorkspaceStyle.TitleBar(this, p);
        _options.Invalidate(true);
        tabBroadcast.Invalidate(true);
    }

    private void RefreshWorkspace()
    {
        if (Disposing || IsDisposed) return;
        bool live = _webServer.IsRunning;
        bool frozen = live && _captureEngine.IsFrozen;
        _state.Text = "●  " + Get(!live ? StringKeys.ShareReady : frozen ? StringKeys.ShareFrozen : StringKeys.ShareLive);
        _state.ForeColor = live && !frozen ? Theme.Live : Theme.Quiet;
        _elapsed.Text = live ? _uptimeStopwatch.Elapsed.ToString(@"hh\:mm\:ss") : "";
        var size = monitorPreview.ResolutionText.Replace(" × ", "x");
        _source.Text = monitorPreview.SourceTitle.Replace(": " + size, "");
        _format.Text = monitorPreview.ResolutionText + (live ? $"  ·  {_broadcaster.CurrentFps} FPS" : "");
        bool inviting = InvitationAvailable;
        monitorPreview.IsLive = live;
        _invite.Text = Get(inviting ? (LocalAddress ? StringKeys.ShareLive : StringKeys.ShareInvite) : StringKeys.ShareSetup);
        _invite.TextAlign = inviting ? ContentAlignment.MiddleLeft : ContentAlignment.MiddleCenter;
        _localOnly.Visible = !live && !_captureEngine.IsRunning && btnStartServer.Enabled;
        _localIcon.Visible = _localOnly.Visible || (inviting && picPairingQr.Image == null);
        _hint.Text = Get(LocalAddress ? StringKeys.ShareLoopback : StringKeys.ShareJoin);
        if (frozen) monitorPreview.LiveBadgeLabel.Text = "● " + Get(StringKeys.ShareFrozen);
        picPairingQr.Visible = inviting && picPairingQr.Image != null;
        btnRefreshIPs.Enabled = !live;
        lblAudioMeterText.Visible = pbAudioMeter.Visible = live && cbAudio.Checked;
        lblUrl.Visible = txtURL.Visible = btnLaunch.Visible = btnLaunch.Enabled = inviting;
        _address.Visible = _hint.Visible = btnCopyUrl.Visible = btnCopyUrl.Enabled = inviting;
        _address.Text = txtURL.Text.Replace("http://", "", StringComparison.OrdinalIgnoreCase);
        _privacy.Visible = inviting;
        bool hasPin = inviting && cbPrivate.Checked && !string.IsNullOrWhiteSpace(txtPassword.Text);
        _pin.Visible = hasPin;
        _pin.Cursor = hasPin ? Cursors.Hand : Cursors.Default;
        toolTipMain.SetToolTip(_pin, hasPin ? Get(StringKeys.MenuNetworkCopyPin) : null);
        _pin.Text = !hasPin ? "" : btnCopyPin.Text == Get(StringKeys.BtnCopied) ? btnCopyPin.Text : txtPassword.Text.Trim();
        toolTipMain.SetToolTip(_address, txtURL.Text);
        toolTipMain.SetToolTip(_source, _source.Text);
        void Set(Button control, string glyph, string title, Style kind = Style.Plain, string? caption = null)
        {
            var button = (Tile)control;
            button.Glyph = glyph;
            button.Caption = caption ?? title;
            button.AccessibleName = title;
            button.Kind = kind;
            button.BackColor = button.Parent?.BackColor ?? Theme.Paper;
            toolTipMain.SetToolTip(button, title);
            button.Invalidate();
        }
        Set(_theme, _currentSettings.DarkMode ? "\uE706" : "\uE708", Get(StringKeys.ShareTheme), caption: "");
        Set(_settings, "\uE713", tabSettings.Text.Replace("&", ""), caption: "");
        Set(_menu, "\uE700", Get(StringKeys.ShareMenu), caption: "");
        Set(_viewerCount, "\uE716", tabViewers.Text, Style.Outline, _broadcaster.ConnectedClientsCount.ToString());
        Set(_configure, _editingOptions ? "\uE80F" : "\uE9E9", Get(_editingOptions ? StringKeys.ShareHome : StringKeys.ShareOptions),
            _editingOptions ? Style.Outline : Style.Plain);
        Set(btnQuickMute, cbAudio.Checked ? "\uE767" : "\uE74F", Get(cbAudio.Checked ? StringKeys.ShareAudioOn : StringKeys.ShareAudioOff));
        Set(btnFreeze, frozen ? "\uE768" : "\uE769", Get(frozen ? StringKeys.ShareResume : StringKeys.ShareFreeze));
        Set(btnStartServer, live ? "\uE71A" : "\uE768", btnStartServer.Enabled
            ? Get(live ? StringKeys.ShareStop : StringKeys.ShareStart) : btnStartServer.Text, live ? Style.Stop : Style.Primary);
        Set(btnSwitchSource, "\uE7F4", Get(StringKeys.ShareChange), Style.Outline);
        Set(btnPopout, _isExpandedPreview ? "\uE73F" : "\uE740", btnPopout.Text, caption: "");
        Set(btnCopyUrl, "\uE8C8", btnCopyUrl.Text == Get(StringKeys.BtnCopied) ? btnCopyUrl.Text : Get(StringKeys.ShareCopy), live ? Style.Primary : Style.Outline);
        Set(_privacy, "", Get(cbPrivate.Checked ? StringKeys.SharePinOn : StringKeys.SharePinOff), Style.Outline);
    }
}
