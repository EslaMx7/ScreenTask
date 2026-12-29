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
    private string Elapsed => _webServer.IsRunning ? _uptimeStopwatch.Elapsed.ToString(@"hh\:mm\:ss") : "";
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
    private bool _editingOptions, _roomyLinks;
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
        tabBroadcast.Controls.AddRange([_logo, _brand, _state, _viewerCount, _theme, _settings, _menu,
            monitorPreview, _source, _format, btnSwitchSource, btnPopout, _rail, _footer, _options]);
        _rail.Controls.AddRange([_localIcon, _localOnly, _invite, picPairingQr, _hint, _address, btnCopyUrl, btnLaunch, _privacy, _pin]);
        _footer.Controls.AddRange([btnQuickMute, btnFreeze, _configure, btnStartServer]);
        _options.Controls.AddRange([lblSource, comboScreens, btnRefreshScreens, cbCaptureMouse,
            lblAudioDevice, comboAudioDevices, btnRefreshAudio, cbAudio, pbAudioMeter, lblAudioMeterText,
            lblAdapter, comboIPs, numPort, btnRefreshIPs, lblUrl, txtURL, cbPrivate,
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
        _address.RightToLeft = _pin.RightToLeft = RightToLeft.No;
        _format.RightToLeft = RightToLeft.No;
        _brand.RightToLeft = RightToLeft.No;
        if (RightToLeft == RightToLeft.Yes) _brand.TextAlign = ContentAlignment.MiddleRight;
        _source.RightToLeft = RightToLeft.No;
        _hint.Text = Get(StringKeys.ShareJoin);
        _localOnly.Name = "localPreviewHint";
        _localOnly.Text = Get(StringKeys.ShareLocal);
        _localOnly.TextAlign = ContentAlignment.MiddleLeft;
        _localIcon.AccessibleRole = AccessibleRole.None;
        _address.Name = "viewerAddress";
        monitorPreview.PreviewBox.Controls.Add(btnPopout);
        btnPopout.BringToFront();
        InitializeLocalPreview();
        picPairingQr.BorderStyle = BorderStyle.None;
        picPairingQr.AccessibleName = Get(StringKeys.TooltipQrEnlarge);
        monitorPreview.SourceTitleLabel.Visible = monitorPreview.LiveBadgeLabel.Visible = false;
        monitorPreview.AudioInfoLabel.Visible = monitorPreview.FpsLabel.Visible = false;

        _viewerCount.Click += (_, _) => SelectTab(1);
        _settings.Click += (_, _) => SelectTab(2);
        _menu.Click += (_, _) => ShowOverflow();
        _theme.Click += (_, _) =>
        {
            SetDarkMode(!_currentSettings.DarkMode);
        };
        _configure.Click += (_, _) => ToggleOptions();
        _privacy.Click += (_, _) => Navigate(Category.Access);
        _pin.Click += (_, _) => { if (cbPrivate.Checked) btnCopyPin_Click(this, EventArgs.Empty); };
        _address.Click += btnLaunch_Click;
        _pin.Name = "sessionPin";
        _address.Cursor = Cursors.Hand;
        ClientSizeChanged += (_, _) => LayoutPages();
        tabControlMain.SelectedIndexChanged += (_, _) =>
        {
            RestoreActivePin();
            _editingOptions = _options.Visible = false;
            LayoutPages();
            RefreshWorkspace();
        };
        tabBroadcast.SizeChanged += (_, _) => LayoutWorkspace();
        Shown += (_, _) => LayoutPages();
        DpiChanged += (_, _) => BeginInvoke(UpdateWorkspaceScale);
        txtURL.TextChanged += (_, _) => RefreshWorkspace();
        txtPassword.TextChanged += (_, _) => RefreshWorkspace();
        cbPrivate.CheckedChanged += (_, _) => { LayoutWorkspace(); RefreshWorkspace(); };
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
        InitializeStudio();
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
        LayoutPages();
    }

    private void SetDarkMode(bool dark)
    {
        if (_currentSettings.DarkMode == dark) return;
        _currentSettings.DarkMode = dark;
        ApplyWorkspaceTheme();
        RefreshWorkspace();
        SaveSettings();
    }

    private void ToggleOptions()
    {
        if (SelectedTabIndex != 0) { GoHome(); return; }
        if (_editingOptions) RestoreActivePin();
        _editingOptions = !_editingOptions;
        _options.Visible = _editingOptions;
        _options.BringToFront();
        if (_editingOptions) _options.AutoScrollPosition = Point.Empty;
        LayoutPages();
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
            ShowOverflow();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // Keep WinForms tab selection and shortcuts. Clip the tab strip on every page.
    private void LayoutPages()
    {
        if (!_studioReady || IsDisposed || Disposing || ClientSize.Width < 1) return;
        tabControlMain.TabStop = false;
        menuStripMain.Visible = statusStripMain.Visible = false;
        int top = LogicalToDeviceUnits(SelectedTabIndex == 0 && !_editingOptions ? 60 : 110);
        int bottom = LogicalToDeviceUnits(64);
        _header.SetBounds(0, 0, ClientSize.Width, LogicalToDeviceUnits(60));
        _footer.SetBounds(0, ClientSize.Height - bottom, ClientSize.Width, bottom);
        _pageHost.SetBounds(0, top, ClientSize.Width, Math.Max(1, ClientSize.Height - top - bottom));
        var page = tabControlMain.DisplayRectangle;
        tabControlMain.SetBounds(-page.Left, -page.Top, _pageHost.Width + 2 * page.Left, _pageHost.Height + page.Top + page.Left);
        ArrangeStudio();
        LayoutWorkspace();
    }

    private void LayoutWorkspace()
    {
        if (!_studioReady || IsDisposed || Disposing || _pageHost.Width < 300) return;
        int D(int n) => LogicalToDeviceUnits(n);
        int w = _pageHost.Width * 96 / DeviceDpi, h = _pageHost.Height * 96 / DeviceDpi + 124;
        int rail = _isExpandedPreview ? 0 : Math.Clamp(w * 31 / 100, 230, 320);
        int left = w - rail;
        void Place(Control c, int x, int y, int width, int height = 40)
        {
            int offset = c.Parent == tabBroadcast ? -D(60) : 0;
            if (RightToLeft == RightToLeft.Yes && c.Parent is { } parent)
                x = parent.ClientSize.Width * 96 / DeviceDpi - x - width;
            c.SetBounds(D(x), D(y) + offset, D(Math.Max(width, 1)), D(Math.Max(height, 1)));
        }
        Place(_logo, 18, 18, 26, 26);
        Place(_brand, 52, 9, 116, 44);
        Place(_website, 170, 11, w - 594);
        Place(_viewerCount, w - 420, 10, 126);
        Place(_theme, w - 290, 10, 40);
        Place(_settings, w - 246, 10, 40);
        Place(_menu, w - 202, 10, 40);
        Place(_state, w - 158, 10, 144);
        Place(btnQuickMute, 12, 10, 136, 44);
        Place(btnFreeze, 154, 10, 145, 44);
        Place(_configure, 309, 10, Math.Min(235, w - 548), 44);
        Place(btnStartServer, w - 226, 10, 208, 44);
        _rail.Visible = !_isExpandedPreview && !_editingOptions;
        foreach (var control in new Control[] { monitorPreview, _source, _format, btnSwitchSource, btnPopout })
            control.Visible = !_editingOptions;
        Place(monitorPreview, 18, 74, left - 36, h - 214);
        Place(_source, 20, h - 128, left - 220, 25);
        Place(_format, 20, h - 103, left - 220, 23);
        btnPopout.SetBounds(monitorPreview.Width - D(46), monitorPreview.Height - D(46), D(36), D(36));
        Place(btnSwitchSource, left - 182, h - 122, 164);
        if (!_isExpandedPreview)
        {
            Place(_rail, left, 60, rail, h - 124);
            int size = Math.Clamp(h - 356, 72, rail - 60);
            int y = Math.Max(4, (h - 124 - size - 224) / 2);
            bool inviting = InvitationAvailable;
            int top = Math.Max(8, (h - 124 - 296) / 2);
            Place(_localIcon, 16, y + 46, rail - 32, size);
            Place(_localOnly, 18, top + 202, rail - 36, 94);
            Place(_invite, 16, inviting ? y : top, rail - 32, 36);
            for (int i = 0; i < 3; i++)
            {
                Place(_summaryNames[i], 16, top + 43 + i * 49, rail / 2 - 18, 48);
                Place(_summaryValues[i], rail / 2, top + 43 + i * 49, rail / 2 - 16, 48);
            }
            Place(picPairingQr, (rail - size) / 2, y + 46, size, size);
            y += size + 52;
            Place(_hint, 16, y, rail - 32, 25);
            Place(_address, 16, y + 25, rail - 32, 26);
            // Split the row by text width. Hide the symbols when a translation needs the space.
            int Wide(Control c, string text) => TextRenderer.MeasureText(text, c.Font).Width * 96 / DeviceDpi + 14;
            int copy = Wide(btnCopyUrl, Get(StringKeys.ShareCopy)), open = Wide(btnLaunch, Get(StringKeys.BtnOpen));
            int row = rail - 38;
            _roomyLinks = copy + open + 54 <= row;
            copy = copy + (row - copy - open) / 2;
            Place(btnCopyUrl, 15, y + 59, copy, 42);
            Place(btnLaunch, 23 + copy, y + 59, row - copy, 42);
            int privacyY = y + 111;
            bool pin = cbPrivate.Checked;
            Place(_privacy, 15, privacyY, rail - (pin ? 104 : 30), 38);
            Place(_pin, rail - 84, privacyY, 70, 38);
        }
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
        lblLanguageRestartHint.ForeColor = p.Action;
        tabControlMain.Invalidate();
        BackColor = _header.BackColor = tabBroadcast.BackColor = p.Paper;
        _options.BackColor = _preferences.BackColor = _audience.BackColor = p.Wash;
        WorkspaceStyle.Apply(_header, p);
        WorkspaceStyle.Apply(_options, p);
        WorkspaceStyle.Apply(_back, p);
        WorkspaceStyle.Apply(_details, p);
        _heading.ForeColor = p.Ink;
        _sessions.BackColor = p.Wash;
        _light.Colors = _dark.Colors = p;
        _light.Checked = !_currentSettings.DarkMode;
        _dark.Checked = _currentSettings.DarkMode;
        _website.ForeColor = p.Action;
        foreach (var row in _rows.Values) StyleRow(row);
        lblAudioDiagInfo.ForeColor = lblFirewallDesc.ForeColor = p.Quiet;
        _rail.BackColor = _footer.BackColor = p.Wash;
        foreach (Control parent in new Control[] { tabBroadcast, _rail, _footer, _options })
        {
            foreach (Control child in parent.Controls)
            {
                if (child is Tile tile) tile.Colors = p;
                if (child is WorkspaceCombo combo) combo.Colors = p;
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
        _format.ForeColor = _hint.ForeColor = p.Quiet;
        _logo.BackColor = p.Paper;
        ((Tile)btnPopout).Colors = Palette.Dark;
        _header.Invalidate(true);
        _footer.Invalidate(true);
        _rail.Invalidate(true);
        foreach (var field in _summaryNames) field.ForeColor = p.Quiet;
        _brand.ForeColor = p.Ink;
        WorkspaceStyle.TitleBar(this, p);
        _options.Invalidate(true);
        tabBroadcast.Invalidate(true);
    }

    private void RefreshWorkspace()
    {
        if (!_studioReady || Disposing || IsDisposed) return;
        bool live = _webServer.IsRunning;
        bool frozen = live && _captureEngine.IsFrozen;
        _state.Text = "●  " + Get(!live ? StringKeys.ShareReady : frozen ? StringKeys.ShareFrozen : StringKeys.ShareLive) +
            (live && (SelectedTabIndex != 0 || _editingOptions) ? "  " + Elapsed : "");
        _state.ForeColor = frozen ? (Theme == Palette.Dark ? Color.FromArgb(255, 203, 114) : Color.FromArgb(148, 83, 0))
            : live ? Theme.Live : Theme.Quiet;
        var size = monitorPreview.ResolutionText.Replace(" × ", "x");
        _source.Text = monitorPreview.SourceTitle.Replace(": " + size, "");
        _format.Text = monitorPreview.ResolutionText + (live ? $"  ·  {_broadcaster.CurrentFps} FPS" : "");
        bool inviting = InvitationAvailable;
        monitorPreview.IsLive = live;
        _invite.Text = Get(inviting ? (LocalAddress ? frozen ? StringKeys.ShareFrozen : StringKeys.ShareLive : StringKeys.ShareInvite) : StringKeys.StudioReady);
        _invite.TextAlign = inviting ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft;
        _stats.Text = $"{statusLabelFps.Text}     ·     {statusLabelData.Text}     ·     {statusLabelUptime.Text}";
        _localOnly.Visible = !live && !_captureEngine.IsRunning && btnStartServer.Enabled;
        _localIcon.Visible = inviting && picPairingQr.Image == null;
        for (int i = 0; i < 3; i++)
            _summaryNames[i].Visible = _summaryValues[i].Visible = _localOnly.Visible;
        _summaryValues[0].Text = _source.Text;
        _summaryValues[1].Text = Get(cbAudio.Checked ? StringKeys.StudioOn : StringKeys.StudioOff);
        _summaryValues[2].Text = Get(cbCaptureMouse.Checked ? StringKeys.StudioVisible : StringKeys.StudioHidden);
        _accessHint.Visible = !cbPrivate.Checked;
        bool loopback = live ? LocalAddress : comboIPs.SelectedIndex >= 0 && comboIPs.SelectedIndex < _adapters.Count &&
            System.Net.IPAddress.TryParse(_adapters[comboIPs.SelectedIndex].IpAddress, out var selectedIp) && System.Net.IPAddress.IsLoopback(selectedIp);
        _accessHint.Text = Get(loopback ? StringKeys.ShareLoopback : StringKeys.StudioPublic);
        txtPassword.Visible = btnCopyPin.Visible = btnGenPin.Visible = cbPrivate.Checked;
        lblSource.Visible = false;
        _hint.Text = Get(LocalAddress ? StringKeys.ShareLoopback : StringKeys.ShareJoin);
        if (live)
        {
            monitorPreview.LiveBadgeLabel.Text = Get(frozen ? StringKeys.ShareFrozen : StringKeys.PreviewLive) + "  " + Elapsed;
            monitorPreview.LiveBadgeLabel.BackColor = frozen ? Color.FromArgb(150, 81, 0) : Color.FromArgb(197, 31, 48);
        }
        picPairingQr.Visible = inviting && picPairingQr.Image != null;
        btnRefreshIPs.Enabled = !live;
        pbAudioMeter.Visible = live && cbAudio.Checked;
        lblAudioMeterText.Visible = !_editingOptions && live && cbAudio.Checked;
        lblUrl.Visible = txtURL.Visible = false;
        btnLaunch.Visible = btnLaunch.Enabled = inviting;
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
        Set(_settings, "\uE713", Get(StringKeys.StudioSettings), SelectedTabIndex == 2 ? Style.Selected : Style.Plain, "");
        Set(_menu, "\uE712", Get(StringKeys.ShareMenu), caption: "");
        Set(_viewerCount, "\uE716", tabViewers.Text, SelectedTabIndex == 1 ? Style.Selected : Style.Plain, Get(StringKeys.StudioViewers) + "  " + _broadcaster.ConnectedClientsCount);
        bool secondary = _editingOptions || SelectedTabIndex != 0;
        Set(_configure, secondary ? "\uE80F" : "\uE9E9", Get(secondary ? StringKeys.ShareHome : StringKeys.StudioShare),
            secondary ? Style.Outline : Style.Plain);
        Set(btnQuickMute, cbAudio.Checked ? "\uE767" : "\uE74F", Get(cbAudio.Checked ? StringKeys.ShareAudioOn : StringKeys.ShareAudioOff));
        Set(btnFreeze, frozen ? "\uE768" : "\uE769", Get(frozen ? StringKeys.ShareResume : StringKeys.ShareFreeze));
        Set(btnStartServer, live ? "\uE71A" : "\uE768", btnStartServer.Enabled
            ? Get(live ? StringKeys.ShareStop : StringKeys.ShareStart) : btnStartServer.Text, live ? Style.Stop : Style.Primary);
        Set(btnSwitchSource, "\uE7F4", Get(StringKeys.StudioSwitch), Style.Outline);
        Set(btnPopout, _isExpandedPreview ? "\uE73F" : "\uE740", btnPopout.Text, caption: "");
        btnPopout.BackColor = Palette.Dark.Paper;
        Set(btnCopyUrl, _roomyLinks ? "\uE8C8" : "", btnCopyUrl.Text == Get(StringKeys.BtnCopied) ? btnCopyUrl.Text : Get(StringKeys.ShareCopy), live ? Style.Primary : Style.Outline);
        Set(btnLaunch, _roomyLinks ? "\uE8A7" : "", Get(StringKeys.MenuFileOpenBrowser), Style.Outline, Get(StringKeys.BtnOpen));
        Set(_privacy, cbPrivate.Checked ? "\uE72E" : "\uE785", Get(StringKeys.StudioManage), Style.Plain,
            cbPrivate.Checked ? Get(StringKeys.StudioAccess) : Get(StringKeys.StudioManage));
        if (SelectedTabIndex == 1) ArrangeAudience();
    }
}
