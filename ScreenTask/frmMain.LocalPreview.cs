namespace ScreenTask;

public partial class frmMain
{
    private bool _previewPending;
    private bool _choosingSource;
    private readonly System.Windows.Forms.Timer _localTimer = new() { Interval = 100 };

    private bool CanPreview() => !IsDisposed && !Disposing && !_isShuttingDown && !_testLifetime.IsCancellationRequested
        && !_choosingSource && SelectedSource != null && monitorPreview.Visible && monitorPreview.Width > 0 && monitorPreview.Height > 0
        && WindowState != FormWindowState.Minimized && btnStartServer.Enabled
        && !_captureEngine.IsRunning && !_webServer.IsRunning;

    private void SyncPreviewTimer()
    {
        if (!IsDisposed && !Disposing) _localTimer.Enabled = CanPreview();
    }

    private void InitializeLocalPreview()
    {
        components!.Add(_localTimer);
        _localTimer.Tick += async (_, _) => await RefreshLocalPreviewAsync();
        monitorPreview.VisibleChanged += (_, _) => SyncPreviewTimer();
        Resize += (_, _) => SyncPreviewTimer();
        btnStartServer.EnabledChanged += (_, _) => SyncPreviewTimer();
        Shown += (_, _) => SyncPreviewTimer();
        monitorPreview.Disposed += (_, _) => monitorPreview.ClearPreview();
    }

    // One local frame at a time. Only the live capture engine can publish frames.
    internal async Task RefreshLocalPreviewAsync()
    {
        if (_previewPending || !CanPreview()) return;
        _previewPending = true;
        var source = _captureEngine.CurrentSource;
        bool cursor = cbCaptureMouse.Checked;
        var size = monitorPreview.ClientSize;
        try
        {
            using var frame = await Task.Run(() =>
            {
                using var full = source.CaptureFrame(cursor);
                if (full == null) return null;
                double scale = Math.Min(1, Math.Min((double)size.Width / full.Width, (double)size.Height / full.Height));
                return new Bitmap(full, Math.Max(1, (int)(full.Width * scale)), Math.Max(1, (int)(full.Height * scale)));
            });
            if (!CanPreview() || source != _captureEngine.CurrentSource) return;
            if (frame == null) monitorPreview.ClearPreview();
            else monitorPreview.UpdatePreview(frame);
        }
        catch (Exception)
        {
            if (CanPreview() && source == _captureEngine.CurrentSource) monitorPreview.ClearPreview();
        }
        finally { _previewPending = false; }
    }
}
