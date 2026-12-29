using ScreenTask.Core.Streaming;
using ScreenTask.Localization;
using ScreenTask.UI;
using static ScreenTask.Localization.LocalizationService;

namespace ScreenTask;

public partial class frmMain
{
    private readonly Panel _audience = new() { Name = "audience" };
    private readonly Panel _sessions = new() { AutoScroll = true };
    private readonly Label _empty = Line("", 14, true);
    private readonly Label _emptyHint = Line("", 10);
    private readonly Tile _emptyAction = new() { Name = "emptyAction", Kind = Style.Outline };
    private readonly Tile _details = new() { Name = "viewerDetails", Glyph = "\uE9D9" };
    private readonly Label _messageTitle = Line("", 11, true);
    private readonly Dictionary<string, Panel> _rows = [];
    private readonly Font _rowName = new("Segoe UI Semibold", 10), _rowInfo = new("Segoe UI", 9), _rowIcon = new("Segoe MDL2 Assets", 15);
    private bool _showDetails;

    private void InitializeAudience()
    {
        tabViewers.Controls.Add(_audience);
        _audience.Controls.AddRange([_sessions, _empty, _emptyHint, _emptyAction, _messageTitle]);
        AddFields(_audience, txtAnnouncement, btnSendAnnouncement, lblAnnouncementStatus);
        _empty.Text = Get(StringKeys.StudioEmpty);
        _empty.TextAlign = _emptyHint.TextAlign = ContentAlignment.MiddleCenter;
        _emptyAction.Click += (_, _) =>
        {
            if (InvitationAvailable) btnCopyUrl_Click(this, EventArgs.Empty);
            else GoHome();
        };
        _messageTitle.Text = Get(StringKeys.StudioMessage);
        btnSendAnnouncement.Text = Get(StringKeys.StudioSend);
        Controls.Add(_details);
        _details.Text = Get(StringKeys.StudioLogs);
        _details.Click += (_, _) =>
        {
            _showDetails = !_showDetails;
            ArrangeAudience();
        };
        // The message form moved to the main view, so the details table takes its space.
        grpAnnouncement.Visible = false;
        tableViewers.RowStyles[1].Height = 0;
        _audience.BringToFront();
        Disposed += (_, _) =>
        {
            _rowName.Dispose();
            _rowInfo.Dispose();
            _rowIcon.Dispose();
        };
    }

    private void SyncRows(IReadOnlyCollection<ViewerSession> sessions)
    {
        if (!_studioReady || IsDisposed) return;
        var ids = sessions.Select(session => session.Id).ToHashSet();
        foreach (var id in _rows.Keys.Where(id => !ids.Contains(id)).ToArray())
        {
            toolTipMain.SetToolTip(_rows[id].Controls[5], null);
            _rows[id].Dispose();
            _rows.Remove(id);
        }
        foreach (var session in sessions)
        {
            string id = session.Id;
            if (!_rows.TryGetValue(id, out var row))
            {
                row = new Panel { Name = "viewerRow", BackColor = Theme.Paper };
                // GDI text cannot draw the session emoji. Use the same symbol font as the buttons.
                var icon = RowLabel(session.DeviceIcon switch { "📱" => "\uE8EA", "🌐" => "\uE774", _ => "\uE977" }, _rowIcon);
                icon.TextAlign = ContentAlignment.MiddleCenter;
                var name = RowLabel(session.DeviceName, _rowName);
                var info = RowLabel("", _rowInfo);
                var latency = RowLabel("", _rowInfo);
                var mute = new Tile { Name = "muteViewer", Colors = Theme };
                var remove = new Tile { Name = "disconnectViewer", Colors = Theme, Glyph = "\uE8F8", Kind = Style.Outline };
                remove.AccessibleName = Get(StringKeys.BtnKickViewer) + " " + session.DeviceName;
                toolTipMain.SetToolTip(remove, remove.AccessibleName);
                mute.Click += (_, _) =>
                {
                    var current = _broadcaster.ConnectedSessions.FirstOrDefault(v => v.Id == id);
                    if (current != null) _broadcaster.SetClientAudioMuted(id, !current.IsAudioMuted);
                    RefreshViewerList();
                };
                remove.Click += async (_, _) =>
                {
                    remove.Enabled = false;
                    try { await _broadcaster.KickClientAsync(id); }
                    finally { if (!IsDisposed && !Disposing) RefreshViewerList(); }
                };
                row.Controls.AddRange([icon, name, info, latency, mute, remove]);
                _sessions.Controls.Add(row);
                _rows.Add(id, row);
                StyleRow(row);
            }
            row.Controls[2].Text = $"{session.BrowserName}   ·   {session.RemoteIp}   ·   {session.FormattedUptime}";
            row.Controls[3].Text = session.RttMs > 0 ? $"{session.RttMs:0} ms" : "…";
            row.Controls[4].Text = Get(session.IsAudioMuted ? StringKeys.BtnUnmuteAudio : StringKeys.BtnMuteAudio);
        }
        if (_rows.Count == 0) _showDetails = false;
        ArrangeAudience();
    }

    // Rows share the form's fonts, because disposing a control does not dispose its font.
    private static Label RowLabel(string text, Font font) => new()
    {
        Text = text,
        Font = font,
        AutoEllipsis = true,
        UseMnemonic = false,
        TextAlign = ContentAlignment.MiddleLeft
    };

    private void StyleRow(Panel row)
    {
        WorkspaceStyle.Apply(row, Theme);
        row.BackColor = Theme.Paper;
        foreach (Control field in row.Controls) field.BackColor = Theme.Paper;
        row.Controls[2].ForeColor = row.Controls[3].ForeColor = Theme.Quiet;
    }

    private void ArrangeAudience()
    {
        if (!_studioReady || SelectedTabIndex != 1)
        {
            _details.Visible = false;
            return;
        }
        int D(int n) => LogicalToDeviceUnits(n);
        int w = _pageHost.Width * 96 / DeviceDpi, h = _pageHost.Height * 96 / DeviceDpi;
        bool populated = _rows.Count > 0;
        _details.Visible = populated;
        _details.Kind = _showDetails ? Style.Selected : Style.Plain;
        _details.SetBounds(D(w - 196), D(64), D(178), D(38));
        _details.BringToFront();
        _audience.Visible = !_showDetails;
        tableViewers.Visible = _showDetails;
        if (_showDetails) return;
        _audience.Bounds = tabViewers.ClientRectangle;
        _empty.Visible = _emptyHint.Visible = _emptyAction.Visible = !populated;
        _emptyHint.Text = Get(InvitationAvailable ? StringKeys.StudioEmptyLive : StringKeys.StudioEmptyIdle);
        _emptyHint.ForeColor = Theme.Quiet;
        _empty.SetBounds(D(20), D(h / 2 - 78), D(w - 40), D(40));
        _emptyHint.SetBounds(D(20), D(h / 2 - 38), D(w - 40), D(34));
        _emptyAction.SetBounds(D((w - 220) / 2), D(h / 2 + 6), D(220), D(42));
        _emptyAction.Text = InvitationAvailable ? btnCopyUrl.Text == Get(StringKeys.BtnCopied)
            ? btnCopyUrl.Text : Get(StringKeys.ShareCopy) : Get(StringKeys.ShareHome);
        foreach (Control field in new Control[] { _sessions, _messageTitle, txtAnnouncement, btnSendAnnouncement, lblAnnouncementStatus })
            field.Visible = populated;
        if (!populated) return;
        _sessions.SetBounds(D(16), D(8), D(w - 32), D(h - 138));
        _sessions.AutoScrollMinSize = new Size(0, D(73 * _rows.Count));
        int y = 0;
        int width = _sessions.ClientSize.Width * 96 / DeviceDpi;
        foreach (var row in _rows.Values)
        {
            row.SetBounds(0, D(y) + _sessions.AutoScrollPosition.Y, D(width), D(68));
            void At(int index, int x, int top, int length, int height)
            {
                if (RightToLeft == RightToLeft.Yes) x = width - x - length;
                row.Controls[index].SetBounds(D(x), D(top), D(length), D(height));
            }
            At(0, 12, 9, 42, 46);
            At(1, 58, 6, width - 392, 26);
            At(2, 58, 33, width - 392, 26);
            At(3, width - 322, 14, 74, 38);
            At(4, width - 246, 14, 181, 40);
            At(5, width - 54, 14, 42, 40);
            y += 73;
        }
        _messageTitle.SetBounds(D(20), D(h - 124), D(w - 40), D(30));
        bool rtl = RightToLeft == RightToLeft.Yes;
        txtAnnouncement.SetBounds(D(rtl ? 166 : 20), D(h - 84), D(w - 186), D(27));
        btnSendAnnouncement.SetBounds(D(rtl ? 20 : w - 152), D(h - 90), D(132), D(39));
        lblAnnouncementStatus.SetBounds(D(20), D(h - 47), D(w - 40), D(42));
    }
}
