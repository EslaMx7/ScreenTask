using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ScreenTask;
using ScreenTask.Core.Capture;
using ScreenTask.Core.Audio;
using ScreenTask.Core.Network;
using ScreenTask.Localization;
using ScreenTask.UI;
using Xunit;

namespace ScreenTask.Tests.UI
{
    public class MainFormUiTests
    {
        [Fact]
        public void DangerText_IsReadableInBothThemes()
        {
            static double Light(Color c)
            {
                static double Part(byte v) => v <= 10 ? v / 3294.6 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
                return 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B);
            }
            foreach (var palette in new[] { Palette.Light, Palette.Dark })
            {
                double a = Light(palette.Red), b = Light(palette.Paper);
                Assert.True((Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05) >= 4.5);
            }
        }

        [Theory]
        [InlineData("en", false)]
        [InlineData("ar", true)]
        public void Dropdowns_UseThemeColorsWithVisualStyles(string culture, bool dark)
        {
            RunInStaWithCulture(culture, () =>
            {
                var settings = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.xml");
                try
                {
                    Assert.True(Application.RenderWithVisualStyles);
                    using var form = new frmMain { SuppressModalDialogsForTesting = true, CustomSettingsFilePath = settings };
                    form.Show();
                    if (dark) FindControl<Button>(form, "theme")!.PerformClick();
                    FindControl<Button>(form, "configure")!.PerformClick();
                    Application.DoEvents();
                    foreach (var combo in new[] { form.comboScreens, form.comboAudioDevices, form.comboIPs })
                    {
                        Assert.True(combo.Visible);
                        using var image = new Bitmap(combo.Width, combo.Height);
                        combo.DrawToBitmap(image, new Rectangle(Point.Empty, combo.Size));
                        var expected = (dark ? Palette.Dark : Palette.Light).Wash.ToArgb();
                        Assert.Equal(expected, image.GetPixel(2, 2).ToArgb());
                        Assert.Equal(expected, image.GetPixel(combo.Width - 3, combo.Height - 3).ToArgb());
                    }
                }
                finally
                {
                    File.Delete(settings);
                }
            });
        }

        [Theory]
        [InlineData("en")]
        [InlineData("ar")]
        [InlineData("de")]
        public void BroadcastWorkspace_ActionsStayAccessibleAtMinimumSize(string culture)
        {
            RunInStaWithCulture(culture, () =>
            {
                var settings = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.xml");
                try
                {
                    using var form = new frmMain { SuppressModalDialogsForTesting = true, CustomSettingsFilePath = settings };
                    form.Show();
                    form.Size = form.MinimumSize;
                    Application.DoEvents();
                    Button Action(string id) => Assert.IsAssignableFrom<Button>(FindControl<Button>(form, id));
                    void Capture(string state)
                    {
                        if (Environment.GetEnvironmentVariable("SCREENTASK_UI_IMAGES") is not { } output) return;
                        Directory.CreateDirectory(output);
                        using var sample = new Bitmap(640, 360);
                        using (var g = Graphics.FromImage(sample)) g.Clear(Color.CadetBlue);
                        form.monitorPreview.UpdatePreview(sample);
                        using var bitmap = new Bitmap(form.Width, form.Height);
                        form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
                        bitmap.Save(Path.Combine(output, $"{culture}-{state}.png"));
                    }
                    Assert.True(form.btnStartServer.Visible);
                    Assert.False(form.picPairingQr.Visible);
                    Assert.False(form.comboIPs.Visible);
                    Assert.False(form.btnFreeze.Enabled);
                    Assert.False(form.CurrentSettings.DarkMode);
                    Assert.False(form.tabControlMain.TabStop);
                    var pin = Assert.IsType<Label>(FindControl<Label>(form, "sessionPin"));
                    Assert.False(pin.Visible);
                    Assert.False(Action("privacy").Visible);
                    Capture("ready");
                    Action("theme").PerformClick();
                    Assert.True(form.CurrentSettings.DarkMode);
                    Action("configure").PerformClick();
                    Assert.True(form.comboIPs.Visible);
                    Assert.IsType<WorkspaceCombo>(form.comboIPs);
                    Assert.True(form.comboAudioDevices.Visible);
                    Assert.False(form.picPairingQr.Visible);
                    Assert.Equal(LocalizationService.Get(StringKeys.ShareHome), Action("configure").AccessibleName);
                    Assert.Equal("\uE80F", Assert.IsType<Tile>(Action("configure")).Glyph);
                    Capture("options");
                    Assert.True(form.numPort.Visible);
                    Assert.False(form.txtPassword.Visible);
                    var adapter = form.comboIPs.Text;
                    if (adapter.Contains("127.0.0.1"))
                        Assert.Equal(LocalizationService.Get(StringKeys.ShareLoopback), ActionLabel("accessHint").Text);
                    else if (!string.IsNullOrEmpty(adapter))
                        Assert.Equal(LocalizationService.Get(StringKeys.StudioPublic), ActionLabel("accessHint").Text);
                    Label ActionLabel(string id) => Assert.IsType<Label>(FindControl<Label>(form, id));
                    form.cbPrivate.Checked = true;
                    Assert.NotEmpty(form.txtPassword.Text);
                    Action("configure").PerformClick();
                    Assert.Equal(LocalizationService.Get(StringKeys.StudioShare), Action("configure").AccessibleName);
                    Assert.False(Action("privacy").Visible);
                    Assert.False(pin.Visible);
                    Capture("private");
                    Action("viewerCount").PerformClick();
                    Assert.Equal(1, form.SelectedTabIndex);
                    form.SelectTab(0);
                    Action("settings").PerformClick();
                    Assert.Equal(2, form.SelectedTabIndex);
                    var tabs = form.tabControlMain;
                    Assert.False(tabs.TabStop);
                    Assert.False(form.MainMenuStrip!.Visible);
                    Assert.False(form.StatusStrip.Visible);
                    Assert.True(form.btnStartServer.Visible);
                    Capture("settings");
                    foreach (string section in new[] { "Appearance", "Video", "Audio", "Network", "Access", "Diagnostics", "About", "General" })
                    {
                        Action("nav" + section).PerformClick();
                        Assert.True(FindControl<WorkspaceSection>(form, "section" + section)!.Visible);
                        if (section == "Audio") Capture("audio");
                    }
                    Action("configure").PerformClick();
                    Assert.Equal(0, form.SelectedTabIndex);
                    foreach (var control in new Control[] { form.btnStartServer, form.btnFreeze, FindControl<Label>(form, "localPreviewHint")!, Action("menu") })
                    {
                        Assert.True(control.Visible, control.Name);
                        Assert.True(form.ClientRectangle.Contains(form.RectangleToClient(
                            control.RectangleToScreen(control.ClientRectangle))), control.Name);
                    }
                    form.Close();
                }
                finally
                {
                    File.Delete(settings);
                }
            });
        }

        [Fact]
        public void MainForm_InitializesWithCompact3TabNativeLayout()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();

                Assert.NotNull(form);
                Assert.Contains("ScreenTask 3.0", form.Text);
                Assert.True(form.ClientSize.Width >= 750, $"Expected ClientSize.Width >= 750, got {form.ClientSize.Width}");
                Assert.True(form.ClientSize.Height >= 550, $"Expected ClientSize.Height >= 550, got {form.ClientSize.Height}");
                Assert.True(form.MinimumSize.Width >= 700, $"Expected MinimumSize.Width >= 700, got {form.MinimumSize.Width}");
                Assert.True(form.MinimumSize.Height >= 500, $"Expected MinimumSize.Height >= 500, got {form.MinimumSize.Height}");

                form.Show();

                // Audio must default to muted / opt-in for presenter
                Assert.False(form.cbAudio.Checked);
                Assert.True(form.comboAudioDevices.Enabled);
                Assert.False(form.pbAudioMeter.Enabled);
                Assert.Contains("Unmute", form.btnQuickMute.Text);
                Assert.Contains("Audio: Off", form.StatusLabelAudio.Text);
                Assert.Equal("Audio: Muted", form.monitorPreview.AudioInfoText);

                var tabControl = FindControl<TabControl>(form, "tabControlMain");
                Assert.NotNull(tabControl);
                Assert.Equal(3, tabControl.TabCount);
                Assert.Equal("Broadcast", form.tabBroadcast.Text);
                Assert.Contains("Connected Viewers", form.tabViewers.Text);
                Assert.Equal("Settings & Logs", form.tabSettings.Text);

                // Verify core controls on Tab 0 (Broadcast)
                var comboScreens = FindControl<ComboBox>(form, "comboScreens");
                Assert.NotNull(comboScreens);
                Assert.True(comboScreens.Items.Count > 0);

                var comboIPs = FindControl<ComboBox>(form, "comboIPs");
                Assert.NotNull(comboIPs);
                Assert.True(comboIPs.Items.Count > 0);

                var btnStartServer = FindControl<Button>(form, "btnStartServer");
                Assert.NotNull(btnStartServer);
                Assert.Contains("START", btnStartServer.Text);

                var txtURL = FindControl<TextBox>(form, "txtURL");
                Assert.NotNull(txtURL);
                Assert.Empty(txtURL.Text);

                var qualitySlider = FindControl<TrackBar>(form, "qualitySlider");
                Assert.NotNull(qualitySlider);
                Assert.Equal(80, qualitySlider.Value);

                // Verify refresh buttons exist and function
                var btnRefreshScreens = FindControl<Button>(form, "btnRefreshScreens");
                var btnRefreshIPs = FindControl<Button>(form, "btnRefreshIPs");
                var btnRefreshAudio = FindControl<Button>(form, "btnRefreshAudio");
                Assert.NotNull(btnRefreshScreens);
                Assert.NotNull(btnRefreshIPs);
                Assert.NotNull(btnRefreshAudio);

                FindControl<Button>(form, "configure")!.PerformClick();
                btnRefreshScreens.PerformClick();
                btnRefreshIPs.PerformClick();
                btnRefreshAudio.PerformClick();

                var hasLoopback = false;
                var hasAllAdapters = false;
                foreach (var item in comboIPs.Items)
                {
                    if (item.ToString()?.Contains("127.0.0.1") == true || item.ToString()?.Contains("Loopback") == true)
                    {
                        hasLoopback = true;
                    }
                    if (item.ToString()?.Contains("All adapters") == true && item.ToString()?.Contains("0.0.0.0") == true)
                    {
                        hasAllAdapters = true;
                    }
                }
                Assert.True(hasLoopback, "comboIPs must include loopback adapter");
                Assert.True(hasAllAdapters, "comboIPs must include All adapters option");
            });
        }

        [Fact]
        public void MainForm_LegacyAllowPublicAccessSettings_MigratesToAllAdaptersAndValidPreviewUrl()
        {
            RunInSta(() =>
            {
                string tempSettingsFile = Path.Combine(Path.GetTempPath(), $"screentask_legacy_public_{Guid.NewGuid():N}.xml");
                try
                {
                    File.WriteAllText(tempSettingsFile, """
                        <?xml version="1.0" encoding="utf-8"?>
                        <AppSettings>
                          <IP>127.0.0.1</IP>
                          <Port>7070</Port>
                          <AllowPublicAccess>true</AllowPublicAccess>
                        </AppSettings>
                        """);

                    using var form = new frmMain();
                    form.CustomSettingsFilePath = tempSettingsFile;
                    form.Show();

                    Assert.NotNull(form.comboIPs.SelectedItem);
                    Assert.Contains("All adapters", form.comboIPs.SelectedItem!.ToString());
                    Assert.Contains("0.0.0.0", form.comboIPs.SelectedItem.ToString());
                    Assert.Empty(form.txtURL.Text);
                    Assert.False(form.btnLaunch.Enabled);
                }
                finally
                {
                    if (File.Exists(tempSettingsFile))
                    {
                        try { File.Delete(tempSettingsFile); } catch { }
                    }
                }
            });
        }

        [Fact]
        public void MainForm_ReactiveSettings_CanBeChangedWithoutErrors()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Show();

                var comboScreens = FindControl<ComboBox>(form, "comboScreens");
                var cbCaptureMouse = FindControl<CheckBox>(form, "cbCaptureMouse");
                var qualitySlider = FindControl<TrackBar>(form, "qualitySlider");
                var comboFps = FindControl<ComboBox>(form, "comboFps");

                Assert.NotNull(comboScreens);
                Assert.NotNull(cbCaptureMouse);
                Assert.NotNull(qualitySlider);
                Assert.NotNull(comboFps);

                if (comboScreens.Items.Count > 0)
                {
                    comboScreens.SelectedIndex = 0;
                }

                cbCaptureMouse.Checked = !cbCaptureMouse.Checked;
                qualitySlider.Value = 65;
                if (comboFps.Items.Count > 1)
                {
                    comboFps.SelectedIndex = 1;
                }
            });
        }

        [Fact]
        public void Settings_FieldLayoutChangesInvalidateThePreviousOutline()
        {
            RunInSta(() =>
            {
                using var panel = new Panel { Size = new Size(300, 100) };
                var field = new NumericUpDown { Location = new Point(10, 10) };
                panel.Controls.Add(field);
                panel.CreateControl();
                WorkspaceStyle.Apply(panel, Palette.Dark);
                Assert.Equal(Palette.Dark.Wash, field.BackColor);

                bool repainted = false;
                panel.Invalidated += (_, e) => repainted |= e.InvalidRect.Contains(panel.ClientRectangle);
                void Check(Action change)
                {
                    repainted = false;
                    change();
                    Assert.True(repainted);
                }

                Check(() => field.Left += 30);
                Check(() => field.Width -= 20);
                Check(() => field.Hide());
                Check(() => field.Show());
                Check(() => panel.Width += 10);
            });
        }

        [Fact]
        public void Settings_FieldsHaveVisibleBordersAcrossThemeChanges()
        {
            RunInSta(() =>
            {
                var settings = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.xml");
                using var form = new frmMain { SuppressModalDialogsForTesting = true, CustomSettingsFilePath = settings };
                form.Disposed += (_, _) => File.Delete(settings);
                form.Show();
                void CheckBorder(Control field)
                {
                    var parent = field.Parent!;
                    using var image = new Bitmap(parent.Width, parent.Height);
                    parent.DrawToBitmap(image, parent.ClientRectangle);
                    var edge = image.GetPixel(field.Left + field.Width / 2, field.Top - 1);
                    Assert.Equal((field.ContainsFocus ? form.WorkspacePalette.Action : form.WorkspacePalette.Outline).ToArgb(), edge.ToArgb());
                    Assert.NotEqual(parent.BackColor.ToArgb(), edge.ToArgb());
                }

                for (int i = 0; i < 2; i++)
                {
                    FindControl<Button>(form, "configure")!.PerformClick();
                    CheckBorder(form.comboIPs);
                    CheckBorder(form.numPort);
                    form.cbPrivate.Checked = true;
                    CheckBorder(form.txtPassword);
                    FindControl<Button>(form, "configure")!.PerformClick();
                    form.SelectTab(2);
                    FindControl<Button>(form, "navGeneral")!.PerformClick();
                    CheckBorder(form.comboLanguage);
                    FindControl<Button>(form, "navVideo")!.PerformClick();
                    CheckBorder(form.comboFps);
                    FindControl<Button>(form, "navAudio")!.PerformClick();
                    CheckBorder(form.comboAudioDevices);
                    form.SelectTab(0);
                    FindControl<Button>(form, "theme")!.PerformClick();
                }
            });
        }

        [Fact]
        public void MainForm_InvitationsOnlyAvailableWhileSharing()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Show();

                void CheckIdle()
                {
                    Assert.False(FindControl<Button>(form, "privacy")!.Visible);
                    Assert.False(FindControl<Label>(form, "sessionPin")!.Visible);
                    Assert.False(form.monitorPreview.LiveBadgeLabel.Visible);
                    Assert.Null(form.picPairingQr.Image);
                    Assert.False(form.picPairingQr.Visible);
                    Assert.False(form.btnCopyUrl.Enabled);
                    Assert.False(form.btnLaunch.Visible);
                    Assert.False(form.menuFileOpenBrowser.Enabled);
                    Assert.False(form.menuFileCopyLink.Enabled);
                    Assert.Empty(form.txtURL.Text);
                }
                CheckIdle();
                Task.Run(() => form.WebServer.StartAsync("127.0.0.1", 0)).GetAwaiter().GetResult();
                form.SyncPairingInfo();
                Assert.Equal(form.WebServer.ServerUrl, form.txtURL.Text);
                Assert.False(form.picPairingQr.Visible);
                Assert.Null(form.picPairingQr.Image);
                Assert.True(form.menuFileOpenBrowser.Enabled);
                Assert.True(form.btnCopyUrl.Enabled);
                Assert.True(form.monitorPreview.LiveBadgeLabel.Visible);
                Assert.True(form.monitorPreview.LiveBadgeLabel.BackColor.R > 150);
                var privacy = FindControl<Button>(form, "privacy")!;
                Assert.True(privacy.Visible);
                privacy.PerformClick();
                Assert.False(form.cbPrivate.Checked);
                Assert.True(form.cbPrivate.Visible);
                form.cbPrivate.Checked = true;
                form.SelectTab(0);
                Assert.True(form.cbPrivate.Checked);
                form.txtPassword.Text = "9374";
                Assert.True(FindControl<Label>(form, "sessionPin")!.Visible);
                form.txtPassword.Clear();
                Assert.True(form.WebServer.RequirePin);
                Assert.Equal("9374", form.WebServer.PinCode);
                form.cbPrivate.Checked = false;
                Task.Run(() => form.WebServer.StopAsync()).GetAwaiter().GetResult();
                form.SyncPairingInfo();
                CheckIdle();
            });
        }

        private sealed class MovingSource : ICaptureSource
        {
            public string Id => "local";
            public string DisplayName => Id;
            public Rectangle Bounds => new(0, 0, 64, 64);
            public bool IsValid => true;
            private int frames;
            public Bitmap CaptureFrame(bool cursor)
            {
                var frame = new Bitmap(64, 64);
                using var graphics = Graphics.FromImage(frame);
                graphics.Clear(Color.FromArgb(Interlocked.Increment(ref frames) % 255, 0, 0));
                return frame;
            }
            public void Dispose() { }
        }

        [Fact]
        public void ViewerRow_MutesAndDisconnectsOnlyItsOwnSession()
        {
            RunInSta(() =>
            {
                var settings = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.xml");
                using var source = new MovingSource();
                using var form = new frmMain { SuppressModalDialogsForTesting = true, CustomSettingsFilePath = settings };
                using var first = new System.Net.WebSockets.ClientWebSocket();
                using var second = new System.Net.WebSockets.ClientWebSocket();
                void Until(Func<bool> ready)
                {
                    var stop = DateTime.UtcNow.AddSeconds(8);
                    while (!ready())
                    {
                        Assert.True(DateTime.UtcNow < stop, "Timed out waiting for the viewer state.");
                        Application.DoEvents();
                        Thread.Sleep(5);
                    }
                }
                Button Row(string name) => form.Controls.Find(name, true).OfType<Button>().First();
                try
                {
                    form.Show();
                    // Use generated frames on loopback. Never expose the developer's desktop.
                    form.CaptureEngine.SetSource(source);
                    var server = form.WebServer;
                    var start = server.StartAsync("127.0.0.1", 0);
                    Until(() => start.IsCompleted);
                    form.SelectTab(1);
                    Assert.Empty(form.Controls.Find("viewerRow", true));
                    Assert.True(FindControl<Button>(form, "emptyAction")!.Visible);
                    foreach (var socket in new[] { first, second })
                    {
                        var connect = socket.ConnectAsync(new Uri($"ws://127.0.0.1:{server.Port}/stream/ws"), CancellationToken.None);
                        Until(() => connect.IsCompleted);
                    }
                    Until(() => form.Controls.Find("viewerRow", true).Length == 2);
                    Row("muteViewer").PerformClick();
                    Assert.Single(form.Broadcaster.ConnectedSessions, session => session.IsAudioMuted);
                    Assert.Equal(LocalizationService.Get(StringKeys.BtnUnmuteAudio), Row("muteViewer").Text);
                    Row("disconnectViewer").PerformClick();
                    Until(() => form.Controls.Find("viewerRow", true).Length == 1);
                    Assert.False(Assert.Single(form.Broadcaster.ConnectedSessions).IsAudioMuted);
                    // A normal exit must tell the remaining viewer that sharing ended.
                    var remaining = new[] { first, second }.Select(socket => Task.Run(async () =>
                    {
                        var buffer = new byte[1 << 16];
                        while ((await socket.ReceiveAsync(buffer, CancellationToken.None)).MessageType !=
                            System.Net.WebSockets.WebSocketMessageType.Close) { }
                        return socket.CloseStatusDescription;
                    })).ToArray();
                    var exit = form.PerformGracefulShutdownAsync();
                    Until(() => exit.IsCompleted && remaining.All(task => task.IsCompleted));
                    Assert.True(remaining.Count(task => task.IsCompletedSuccessfully && task.Result == "Sharing ended") == 1,
                        string.Join(" | ", remaining.Select(task => task.Exception?.ToString() ?? task.Result)));
                }
                finally
                {
                    File.Delete(settings);
                }
            });
        }

        [Fact]
        public void Picker_FilterHidesSelectionAndRequiresExplicitReselection()
        {
            RunInSta(() =>
            {
                using var source = new MovingSource();
                using var picker = new SourceSelectionForm([source], source);
                picker.Show();
                var search = FindControl<TextBox>(picker, "windowSearch")!;
                Assert.True(picker.btnSelect.Enabled);
                search.Text = "missing";
                Assert.False(picker.btnSelect.Enabled);
                Assert.Null(picker.SelectedSource);
                search.Clear();
                Assert.False(picker.btnSelect.Enabled);
                var card = Assert.Single(picker.WindowCards);
                card.PerformClick();
                Assert.Same(source, picker.SelectedSource);
                picker.Close();
            });
        }

        [Fact]
        public void LocalPreview_RefreshesWithoutSharing()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Show();
                form.CaptureEngine.SetSource(new MovingSource());
                var stop = DateTime.UtcNow.AddSeconds(3);
                while (DateTime.UtcNow < stop)
                {
                    Application.DoEvents();
                    if (form.monitorPreview.PreviewBox.Image is Bitmap { Width: 64 } image && image.GetPixel(0, 0).R >= 2) break;
                    Thread.Sleep(10);
                }
                var shown = Assert.IsType<Bitmap>(form.monitorPreview.PreviewBox.Image);
                Assert.Equal(64, shown.Width);
                Assert.True(shown.GetPixel(0, 0).R >= 2);
                Assert.False(form.CaptureEngine.IsRunning);
                Assert.False(form.WebServer.IsRunning);
                Assert.False(form.CaptureEngine.AudioService.IsRunning);
            });
        }

        [Fact]
        public void MicTest_UsesIndependentInputWhenStreamingAudioIsOff()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Show();
                form.SelectTab(2);
                FindControl<Button>(form, "navAudio")!.PerformClick();
                Assert.Equal(["comboAudioDevices"], FindControl<WorkspaceSection>(form, "sectionAudio")!.Controls.OfType<ComboBox>().Select(c => c.Name));
                void Pick(AudioDeviceDescriptor device)
                {
                    form._audioDevices.Add(device);
                    form.comboAudioDevices.Items.Add(device.Name);
                    form.comboAudioDevices.SelectedIndex = form._audioDevices.Count - 1;
                }
                var testInput = new AudioDeviceDescriptor("test", "Test input", true, null);
                Pick(testInput);
                Assert.Equal(LocalizationService.Get(StringKeys.TestInput), form.lblAudioDiagInfo.Text);
                AudioDeviceDescriptor? used = null;
                form.RunMicTest = (input, tick, level, _) =>
                {
                    used = input;
                    tick(3);
                    level(0.50f);
                    Assert.Equal(50, FindControl<ProgressBar>(form, "testLevel")!.Value);
                    tick(0);
                    return Task.CompletedTask;
                };
                form.btnTestMic.PerformClick();
                Assert.Same(testInput, used);
                Assert.True(form.btnTestMic.Enabled);
                Assert.False(form.cbAudio.Checked);
                Assert.False(form.CaptureEngine.AudioService.IsRunning);
                Pick(new AudioDeviceDescriptor("speaker", "Test output", false, null));
                Assert.False(form.btnTestMic.Enabled);
                Assert.Equal(LocalizationService.Get(StringKeys.StudioPickMic), form.lblAudioDiagInfo.Text);
            });
        }

        [Fact]
        public void MainForm_AudioAndSecurityControls_ToggleProperly()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Show();

                var cbAudio = FindControl<CheckBox>(form, "cbAudio");
                var comboAudioDevices = FindControl<ComboBox>(form, "comboAudioDevices");
                var pbAudioMeter = FindControl<ProgressBar>(form, "pbAudioMeter");
                var cbPrivate = FindControl<CheckBox>(form, "cbPrivate");
                var txtPassword = FindControl<TextBox>(form, "txtPassword");
                var btnQuickMute = FindControl<Button>(form, "btnQuickMute");

                Assert.NotNull(cbAudio);
                Assert.NotNull(comboAudioDevices);
                Assert.NotNull(pbAudioMeter);
                Assert.NotNull(cbPrivate);
                Assert.NotNull(txtPassword);
                Assert.NotNull(btnQuickMute);

                cbAudio.Checked = false;
                Assert.True(comboAudioDevices.Enabled);
                Assert.False(pbAudioMeter.Enabled);
                Assert.Contains("Unmute", btnQuickMute.Text);

                cbAudio.Checked = true;
                Assert.True(comboAudioDevices.Enabled);
                Assert.True(pbAudioMeter.Enabled);
                Assert.Contains("Mute", btnQuickMute.Text);

                btnQuickMute.PerformClick();
                Assert.False(cbAudio.Checked);
                Assert.Contains("Unmute", btnQuickMute.Text);

                cbPrivate.Checked = false;
                Assert.False(txtPassword.Enabled);

                cbPrivate.Checked = true;
                Assert.True(txtPassword.Enabled);
                Assert.False(string.IsNullOrEmpty(txtPassword.Text));
            });
        }

        [Fact]
        public void MainForm_AudioTestAndFirewallControls_ExistOnSettingsTab()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Show();
                form.SelectTab(2);

                Assert.NotNull(form.grpDiagnosticsFirewall);
                Assert.NotNull(form.btnTestSpeaker);
                Assert.NotNull(form.btnTestMic);
                Assert.NotNull(form.btnFirewallRule);
                Assert.NotNull(form.lblAudioDiagInfo);
            });
        }

        [Fact]
        public void MainForm_TabNavigation_TracksSelectedTabIndex()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Show();

                Assert.Equal(0, form.SelectedTabIndex);

                form.SelectTab(1);
                Assert.Equal(1, form.SelectedTabIndex);

                form.SelectTab(2);
                Assert.Equal(2, form.SelectedTabIndex);

                form.SelectTab(0);
                Assert.Equal(0, form.SelectedTabIndex);
            });
        }

        [Fact]
        public void MainForm_ConnectedViewersTab_ListViewAndActionsFunctionProperly()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Show();
                form.SelectTab(1);

                Assert.NotNull(form.lvViewers);
                Assert.Equal(7, form.lvViewers.Columns.Count);
                Assert.Empty(form.lvViewers.Items);
                Assert.False(form.btnMuteSelectedViewer.Enabled);
                Assert.False(form.btnKickSelectedViewer.Enabled);

                Assert.False(form.btnSendAnnouncement.Visible);
                Assert.True(FindControl<Button>(form, "emptyAction")!.Visible);

                // Connect simulated live client session
                using var dummyWs = new DummyWebSocket();
                form.Broadcaster.AddVideoClient(
                    "session-iphone-1",
                    dummyWs,
                    "192.168.1.182",
                    "Mozilla/5.0 (iPhone; CPU iPhone OS 17_4 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.4 Mobile/15E148 Safari/604.1"
                );
                form.RefreshViewerList();
                Application.DoEvents();

                Assert.Single(form.lvViewers.Items);
                Assert.Contains("(1)", form.tabViewers.Text);
                var row = form.lvViewers.Items[0];
                Assert.Contains("iPhone", row.SubItems[0].Text);
                Assert.Equal("192.168.1.182", row.SubItems[1].Text);
                Assert.Contains("Safari", row.SubItems[2].Text);
                Assert.Equal("Active", row.SubItems[6].Text);

                // Row is auto-selected, so action buttons are enabled
                Assert.True(form.btnMuteSelectedViewer.Enabled);
                Assert.True(form.btnKickSelectedViewer.Enabled);

                // Update telemetry
                form.Broadcaster.UpdateTelemetry("session-iphone-1", 18.2, "Touch Zoom 2.0x");
                form.RefreshViewerList();
                Assert.Equal("Touch Zoom 2.0x", form.lvViewers.Items[0].SubItems[3].Text);

                Assert.True(form.btnSendAnnouncement.Visible);
                Assert.True(FindControl<Button>(form, "muteViewer")!.Visible);
                FindControl<Button>(form, "viewerDetails")!.PerformClick();
                // Toggle mute on selected viewer
                form.btnMuteSelectedViewer.PerformClick();
                Assert.Equal("Muted", form.lvViewers.Items[0].SubItems[6].Text);
                Assert.Contains("Unmute", form.btnMuteSelectedViewer.Text);

                form.btnMuteSelectedViewer.PerformClick();
                Assert.Equal("Active", form.lvViewers.Items[0].SubItems[6].Text);
                Assert.Contains("Mute", form.btnMuteSelectedViewer.Text);

                // Disconnect selected viewer
                form.btnKickSelectedViewer.PerformClick();
                Application.DoEvents();

                form.RefreshViewerList();
                Assert.Empty(form.lvViewers.Items);
                Assert.Contains("(0)", form.tabViewers.Text);
            });
        }

        [Fact]
        public void MainForm_ConfidenceMonitorAndTelemetry_Initialized()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Show();

                var monitor = FindControl<Control>(form, "monitorPreview");
                Assert.NotNull(monitor);

                Assert.NotNull(form.statusLabelViewers);
                Assert.NotNull(form.statusLabelFps);
                Assert.NotNull(form.statusLabelData);
                Assert.NotNull(form.statusLabelUptime);
                Assert.Contains("viewer", form.statusLabelViewers.Text);
                Assert.Contains("FPS", form.statusLabelFps.Text);
                Assert.Contains("MB", form.statusLabelData.Text);
                Assert.Contains("00:00:00", form.statusLabelUptime.Text);
            });
        }

        [Fact]
        public void MainForm_PinGenerator_GeneratesValidPin()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Show();

                var cbPrivate = FindControl<CheckBox>(form, "cbPrivate");
                var txtPassword = FindControl<TextBox>(form, "txtPassword");
                var btnGenPin = FindControl<Button>(form, "btnGenPin");

                Assert.NotNull(cbPrivate);
                Assert.NotNull(txtPassword);
                Assert.NotNull(btnGenPin);

                cbPrivate.Checked = true;
                FindControl<Button>(form, "configure")!.PerformClick();
                btnGenPin.PerformClick();
                Assert.False(string.IsNullOrWhiteSpace(txtPassword.Text));
                Assert.True(int.TryParse(txtPassword.Text, out int pinNum));
                Assert.InRange(pinNum, 1000, 9999);
            });
        }

        [Fact]
        public void MainForm_StatusStrip_DisplaysStatsAndShortCopyright()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Show();

                var statusStrip = form.StatusStrip;
                Assert.NotNull(statusStrip);
                Assert.Equal(DockStyle.Bottom, statusStrip.Dock);
                Assert.Equal(7, statusStrip.Items.Count);

                Assert.NotNull(form.StatusLabelServer);
                Assert.True(form.StatusLabelServer.Spring);
                Assert.Contains("Ready to stream", form.StatusLabelServer.Text);

                Assert.NotNull(form.StatusLabelViewers);
                Assert.Contains("0 viewers", form.StatusLabelViewers.Text);

                Assert.NotNull(form.StatusLabelFps);
                Assert.Contains("0 FPS", form.StatusLabelFps.Text);

                Assert.NotNull(form.StatusLabelData);
                Assert.Contains("0.0 MB", form.StatusLabelData.Text);

                Assert.NotNull(form.StatusLabelUptime);
                Assert.Contains("00:00:00", form.StatusLabelUptime.Text);

                Assert.NotNull(form.StatusLabelAudio);
                Assert.Contains("Audio:", form.StatusLabelAudio.Text);

                Assert.NotNull(form.StatusLabelCopyright);
                Assert.Contains("© 2014-2026 Eslam Hamouda", form.StatusLabelCopyright.Text);
                Assert.True(form.StatusLabelCopyright.IsLink);
                Assert.Contains("screentask.eslamx.com", form.StatusLabelCopyright.ToolTipText);

                var cbAudio = FindControl<CheckBox>(form, "cbAudio");
                Assert.NotNull(cbAudio);

                cbAudio.Checked = true;
                Assert.Contains("Audio: On", form.StatusLabelAudio.Text);

                cbAudio.Checked = false;
                Assert.Contains("Audio: Off", form.StatusLabelAudio.Text);
            });
        }

        [Theory]
        [InlineData("en", true)]
        [InlineData("ar", true)]
        [InlineData("de", false)]
        public void WorkspaceDialogs_KeepThemeAndSafeDefaults(string culture, bool dark)
        {
            RunInStaWithCulture(culture, () =>
            {
                using var host = new frmMain { SuppressModalDialogsForTesting = true };
                host.Show();
                if (dark) FindControl<Button>(host, "theme")!.PerformClick();
                var palette = host.WorkspacePalette;
                void Check(Form dialog, string name)
                {
                    dialog.Show(host);
                    Assert.Equal(palette.Paper, dialog.BackColor);
                    Assert.Equal(host.RightToLeftLayout, dialog.RightToLeftLayout);
                    if (Environment.GetEnvironmentVariable("SCREENTASK_UI_IMAGES") is not { } output) return;
                    Directory.CreateDirectory(output);
                    using var bitmap = new Bitmap(dialog.Width, dialog.Height);
                    dialog.DrawToBitmap(bitmap, new Rectangle(Point.Empty, dialog.Size));
                    bitmap.Save(Path.Combine(output, $"{culture}-{name}.png"));
                }

                using var picker = new SourceSelectionForm(Array.Empty<ICaptureSource>());
                Check(picker, "picker");
                Assert.False(picker.btnSelect.Enabled);
                Assert.Equal(Style.Primary, Assert.IsType<Tile>(picker.btnSelect).Kind);
                picker.Close();

                using var feedback = new FeedbackForm();
                Check(feedback, "feedback");
                var template = feedback.txtDetails.Text;
                feedback.cbIncludeDiagnostics.Checked = false;
                Assert.False(feedback.txtDiagnostics.Visible);
                var toggle = feedback.cbIncludeDiagnostics;
                Assert.True(toggle.Parent!.ClientRectangle.Contains(toggle.Bounds));
                feedback.cbIncludeDiagnostics.Checked = true;
                Assert.True(feedback.txtDiagnostics.Visible);
                Assert.Equal(template, feedback.txtDetails.Text);
                feedback.Close();

                using var confirm = new WorkspacePrompt(LocalizationService.Get(StringKeys.DialogExitConfirmMsg),
                    LocalizationService.Get(StringKeys.DialogExitConfirmTitle), MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question, MessageBoxDefaultButton.Button2, palette);
                Check(confirm, "exit");
                Assert.Same(confirm.CancelButton, confirm.AcceptButton);
                Assert.Same(confirm.CancelButton, confirm.ActiveControl);
                var message = FindControl<TextBox>(confirm, "message")!;
                Assert.Equal(LocalizationService.Get(StringKeys.DialogExitConfirmMsg).ReplaceLineEndings("\r\n"), message.Text);
                Assert.Equal(DialogResult.No, confirm.AcceptButton!.DialogResult);
                confirm.Close();
            });
        }

        [Fact]
        public void SourceSelectionForm_VisualSourcePickerDialog_DisplaysTabsAndCards()
        {
            RunInSta(() =>
            {
                var sources = new ICaptureSource[] { new ScreenCaptureSource(0) };
                using var picker = new SourceSelectionForm(sources, sources[0]);
                picker.Show();

                Assert.NotNull(picker.tabControlSources);
                Assert.Equal(2, picker.tabControlSources.TabCount);
                Assert.NotNull(picker.flowDisplays);
                Assert.NotNull(picker.flowWindows);
                Assert.NotNull(picker.lblSelectedSource);

                Assert.True(picker.DisplayCards.Count > 0, "Should have at least 1 physical display card");
                var firstDisplayCard = picker.DisplayCards[0];
                Assert.NotNull(firstDisplayCard);
                Assert.True(firstDisplayCard.IsSelected);
                Assert.True(firstDisplayCard.lblSelectedBadge.Visible);
                Assert.Contains("Selected:", picker.lblSelectedSource.Text);

                using var dummyThumb = new Bitmap(180, 100);
                firstDisplayCard.UpdateThumbnail(dummyThumb);
                Assert.NotNull(firstDisplayCard.picThumbnail.Image);

                picker.tabControlSources.SelectedTab = picker.tabWindows;
                Assert.Null(picker.SelectedSource);
                Assert.False(picker.btnSelect.Enabled);
                picker.btnRefresh.PerformClick();
                Assert.Null(picker.SelectedSource);
                Assert.False(picker.btnSelect.Enabled);
            });
        }

        [Fact]
        public void MainForm_MenuStrip_InitializesWithCorrectStructure()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Show();

                var menuStrip = FindControl<MenuStrip>(form, "menuStripMain");
                Assert.NotNull(menuStrip);
                Assert.Equal(DockStyle.Top, menuStrip.Dock);
                Assert.Same(menuStrip, form.MainMenuStrip);

                Assert.Equal(6, menuStrip.Items.Count);
                var fileMenu = menuStrip.Items["menuFile"] as ToolStripMenuItem;
                var viewMenu = menuStrip.Items["menuView"] as ToolStripMenuItem;
                var captureMenu = menuStrip.Items["menuCapture"] as ToolStripMenuItem;
                var networkMenu = menuStrip.Items["menuNetwork"] as ToolStripMenuItem;
                var helpMenu = menuStrip.Items["menuHelp"] as ToolStripMenuItem;
                var feedbackQuickMenu = menuStrip.Items["menuFeedbackQuick"] as ToolStripMenuItem;

                Assert.NotNull(fileMenu);
                Assert.NotNull(viewMenu);
                Assert.NotNull(captureMenu);
                Assert.NotNull(networkMenu);
                Assert.NotNull(helpMenu);
                Assert.NotNull(feedbackQuickMenu);
                Assert.Equal(ToolStripItemAlignment.Right, feedbackQuickMenu!.Alignment);

                var reportBugItem = helpMenu!.DropDownItems["menuHelpReportBug"] as ToolStripMenuItem;
                var requestFeatureItem = helpMenu.DropDownItems["menuHelpRequestFeature"] as ToolStripMenuItem;
                var checkUpdatesItem = helpMenu.DropDownItems["menuHelpCheckUpdates"] as ToolStripMenuItem;
                Assert.NotNull(reportBugItem);
                Assert.NotNull(requestFeatureItem);
                Assert.NotNull(checkUpdatesItem);

                // Clicking status bar viewer label switches to Connected Viewers tab
                form.statusLabelViewers.PerformClick();
                Assert.Equal(1, form.SelectedTabIndex);
                form.SelectTab(0);

                var toggleBroadcast = fileMenu!.DropDownItems["menuFileToggleBroadcast"] as ToolStripMenuItem;
                var copyLink = fileMenu.DropDownItems["menuFileCopyLink"] as ToolStripMenuItem;
                var openBrowser = fileMenu.DropDownItems["menuFileOpenBrowser"] as ToolStripMenuItem;
                var exitItem = fileMenu.DropDownItems["menuFileExit"] as ToolStripMenuItem;

                Assert.NotNull(toggleBroadcast);
                Assert.NotNull(copyLink);
                Assert.NotNull(openBrowser);
                Assert.NotNull(exitItem);
                Assert.Contains("Start sharing", toggleBroadcast!.Text);
                Assert.Equal(Keys.Control | Keys.B, toggleBroadcast.ShortcutKeys);

                // View menu – 3 tabs
                Assert.Equal(3, viewMenu!.DropDownItems.Count);
                var viewBroadcast = viewMenu.DropDownItems["menuViewBroadcast"] as ToolStripMenuItem;
                var viewViewers = viewMenu.DropDownItems["menuViewViewers"] as ToolStripMenuItem;
                var viewSettings = viewMenu.DropDownItems["menuViewSettings"] as ToolStripMenuItem;

                Assert.NotNull(viewBroadcast);
                Assert.NotNull(viewViewers);
                Assert.NotNull(viewSettings);

                viewSettings!.PerformClick();
                Assert.Equal(2, form.SelectedTabIndex);
                viewBroadcast!.PerformClick();
                Assert.Equal(0, form.SelectedTabIndex);

                // Capture menu sync
                var captureShowMouse = captureMenu!.DropDownItems["menuCaptureShowMouse"] as ToolStripMenuItem;
                var captureAudio = captureMenu.DropDownItems["menuCaptureEnableAudio"] as ToolStripMenuItem;
                var captureRefresh = captureMenu.DropDownItems["menuCaptureRefreshSources"] as ToolStripMenuItem;

                Assert.NotNull(captureShowMouse);
                Assert.NotNull(captureAudio);
                Assert.NotNull(captureRefresh);
                Assert.Equal(Keys.F5, captureRefresh!.ShortcutKeys);

                var cbAudio = FindControl<CheckBox>(form, "cbAudio");
                Assert.NotNull(cbAudio);
                bool initialAudioState = cbAudio!.Checked;

                form.UpdateMenuStripState();
                Assert.Equal(initialAudioState, captureAudio!.Checked);

                cbAudio.Checked = !initialAudioState;
                form.UpdateMenuStripState();
                Assert.Equal(!initialAudioState, captureAudio.Checked);
            });
        }

        [Fact]
        public void MainForm_CloseToTrayAndSettings_PersistAndSurviveRestart()
        {
            RunInSta(() =>
            {
                string tempSettingsFile = Path.Combine(Path.GetTempPath(), $"screentask_test_settings_{Guid.NewGuid():N}.xml");
                try
                {
                    using (var form1 = new frmMain())
                    {
                        form1.CustomSettingsFilePath = tempSettingsFile;
                        form1.Show();

                        Assert.True(form1.cbCloseToTray.Checked, "Minimize to tray should be checked by default.");

                        form1.cbCloseToTray.Checked = false;
                        form1.numPort.Value = 9191;
                        form1.cbPrivate.Checked = true;
                        form1.txtPassword.Text = "8899";
                        form1.cbCaptureMouse.Checked = false;
                        form1.cbAutoStart.Checked = true;
                        form1.cbMiniStart.Checked = true;
                        form1.qualitySlider.Value = 60;
                        form1.comboFps.SelectedIndex = 2;

                        form1.SaveSettings();
                    }

                    Assert.True(File.Exists(tempSettingsFile), "Settings file must exist after SaveSettings.");

                    using (var form2 = new frmMain())
                    {
                        form2.CustomSettingsFilePath = tempSettingsFile;
                        // Verify persistence without starting a server on the user's preferred adapter.
                        form2.LoadSettings();

                        Assert.False(form2.cbCloseToTray.Checked);
                        Assert.Equal(9191, (int)form2.numPort.Value);
                        Assert.True(form2.cbPrivate.Checked);
                        Assert.Equal("8899", form2.txtPassword.Text);
                        Assert.False(form2.cbCaptureMouse.Checked);
                        Assert.True(form2.cbAutoStart.Checked);
                        Assert.True(form2.cbMiniStart.Checked);
                        Assert.Equal(60, form2.qualitySlider.Value);
                        Assert.Equal(2, form2.comboFps.SelectedIndex);
                    }
                }
                finally
                {
                    if (File.Exists(tempSettingsFile))
                    {
                        try { File.Delete(tempSettingsFile); } catch { }
                    }
                }
            });
        }

        [Fact]
        public void MainForm_ActiveBroadcast_GracefulShutdownCompletesWithoutHanging()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.SuppressModalDialogsForTesting = true;
                form.Show();

                int loopbackIdx = -1;
                for (int i = 0; i < form.comboIPs.Items.Count; i++)
                {
                    if (form.comboIPs.Items[i]?.ToString()?.Contains("127.0.0.1") == true)
                    {
                        loopbackIdx = i;
                        break;
                    }
                }
                if (loopbackIdx >= 0) form.comboIPs.SelectedIndex = loopbackIdx;
                form.numPort.Value = 18765;

                form.btnStartServer.PerformClick();
                Application.DoEvents();

                Assert.True(form.WebServer.IsRunning, "Web server should be running after start broadcast.");
                Assert.True(form.CaptureEngine.IsRunning, "Capture engine should be running after start broadcast.");

                Assert.True(form.btnFreeze.Enabled);
                form.btnFreeze.PerformClick();
                Assert.True(form.CaptureEngine.IsFrozen);
                form.btnFreeze.PerformClick();
                Assert.False(form.CaptureEngine.IsFrozen);

                var shutdownTask = form.PerformGracefulShutdownAsync();
                bool completed = shutdownTask.Wait(TimeSpan.FromSeconds(5));

                Assert.True(completed, "Graceful shutdown must complete within timeout without hanging!");
                Assert.False(form.WebServer.IsRunning, "Web server must be stopped after shutdown.");
                Assert.False(form.CaptureEngine.IsRunning, "Capture engine must be stopped after shutdown.");
            });
        }

        [Fact]
        public void MainForm_ActiveBroadcast_FormClosingHandlesGracefulShutdown()
        {
            RunInSta(() =>
            {
                var form = new frmMain();
                form.SuppressModalDialogsForTesting = true;
                form.cbCloseToTray.Checked = false;
                form.Show();

                int loopbackIdx = -1;
                for (int i = 0; i < form.comboIPs.Items.Count; i++)
                {
                    if (form.comboIPs.Items[i]?.ToString()?.Contains("127.0.0.1") == true)
                    {
                        loopbackIdx = i;
                        break;
                    }
                }
                if (loopbackIdx >= 0) form.comboIPs.SelectedIndex = loopbackIdx;
                form.numPort.Value = 18766;

                form.btnStartServer.PerformClick();
                Application.DoEvents();

                Assert.True(form.WebServer.IsRunning);

                form.Close();

                for (int i = 0; i < 40 && !form.IsDisposed; i++)
                {
                    Application.DoEvents();
                    Thread.Sleep(50);
                }

                Assert.False(form.WebServer.IsRunning, "Web server must stop when form closes.");
                Assert.False(form.CaptureEngine.IsRunning, "Capture engine must stop when form closes.");
            });
        }

        [Fact]
        public void MainForm_ExpandPreview_TogglesConfidenceMonitorSize()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Show();

                Assert.NotNull(form.btnPopout);
                Assert.Contains("Expand Preview", form.btnPopout.Text);

                form.btnPopout.PerformClick();
                Assert.Contains("Normal View", form.btnPopout.Text);

                form.btnPopout.PerformClick();
                Assert.Contains("Expand Preview", form.btnPopout.Text);
            });
        }

        [Fact]
        public void FeedbackForm_GeneratesPredefinedTemplatesAndDiagnosticsForGitHubAndEmail()
        {
            RunInSta(() =>
            {
                using var mainForm = new frmMain();
                mainForm.Show();
                mainForm.Log("Sample diagnostic log entry");
                Application.DoEvents();

                Assert.NotNull(mainForm.btnReportIssue);
                Assert.Contains("Report Bug", mainForm.btnReportIssue.Text);

                var snapshot = mainForm.BuildFeedbackDiagnosticsSnapshot();
                Assert.Equal("3.0.0", snapshot.AppVersion);
                Assert.False(snapshot.IsAudioEnabled);
                Assert.Contains("Sample diagnostic log entry", snapshot.RecentLogLines);

                using var feedbackForm = new FeedbackForm(snapshot, FeedbackType.BugReport);
                feedbackForm.Show();

                Assert.True(feedbackForm.rbBugReport.Checked);
                Assert.False(feedbackForm.rbFeatureRequest.Checked);
                Assert.False(feedbackForm.cbIncludeDiagnostics.Checked);
                Assert.DoesNotContain("Sample diagnostic log entry", feedbackForm.BuildFullReportText());
                feedbackForm.cbIncludeDiagnostics.Checked = true;
                feedbackForm.txtDetails.Text = "Audio stops after one minute.";
                Assert.Contains("ScreenTask Version: 3.0.0", feedbackForm.txtDiagnostics.Text);
                Assert.Contains("Sample diagnostic log entry", feedbackForm.txtDiagnostics.Text);

                feedbackForm.txtTitle.Text = "Audio stutters on second monitor";
                string ghUrl = feedbackForm.BuildGitHubIssueUrl();
                Assert.StartsWith("https://github.com/EslaMx7/ScreenTask/issues/new?", ghUrl);
                Assert.Contains("labels=bug", ghUrl);
                Assert.Contains(Uri.EscapeDataString("[Bug]: Audio stutters on second monitor"), ghUrl);

                string mailtoUri = feedbackForm.BuildMailtoUri();
                Assert.StartsWith("mailto:support@eslamx.com?subject=", mailtoUri);
                Assert.Contains(Uri.EscapeDataString("Audio stutters on second monitor"), mailtoUri);

                // Preserve the report when changing its type.
                feedbackForm.rbFeatureRequest.Checked = true;
                Assert.Equal("Audio stops after one minute.", feedbackForm.txtDetails.Text);
                string featureGhUrl = feedbackForm.BuildGitHubIssueUrl();
                Assert.Contains("labels=enhancement", featureGhUrl);

                // Exercise both paths without replacing the user's clipboard.
                string copied = "";
                feedbackForm.CopyText = text => copied = text;
                feedbackForm.btnCopyMessage.PerformClick();
                Assert.Contains("Copied full report", feedbackForm.lblStatus.Text);
                Assert.Contains(feedbackForm.txtDetails.Text.Trim(), copied);
                Assert.Contains("Sample diagnostic log entry", copied);
                feedbackForm.CopyText = _ => throw new System.Runtime.InteropServices.ExternalException();
                feedbackForm.btnCopyMessage.PerformClick();
                Assert.Equal(LocalizationService.Get(StringKeys.FeedbackStatusCopyFail), feedbackForm.lblStatus.Text);
            });
        }

        [Fact]
        public void FeedbackForm_CreateCrashReportDialog_PopulatesExceptionTitleAndStack()
        {
            RunInSta(() =>
            {
                var ex = new InvalidOperationException("Simulated capture pipeline crash");
                using var crashDialog = FeedbackForm.CreateCrashReportDialog(ex);
                crashDialog.Show();

                Assert.True(crashDialog.rbBugReport.Checked);
                Assert.Contains("Unhandled InvalidOperationException: Simulated capture pipeline crash", crashDialog.txtTitle.Text);
                Assert.Contains("Unhandled Exception Details:", crashDialog.txtDiagnostics.Text);
                Assert.Contains("Simulated capture pipeline crash", crashDialog.txtDiagnostics.Text);
            });
        }

        private sealed class FakeGitHub(Func<Uri, HttpResponseMessage> answer) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
                Task.FromResult(answer(request.RequestUri!));
        }

        private static HttpResponseMessage Redirect(string target)
        {
            var response = new HttpResponseMessage(System.Net.HttpStatusCode.Found);
            response.Headers.Location = new Uri(target, UriKind.RelativeOrAbsolute);
            return response;
        }

        [Theory]
        [InlineData("v2.3", false)]
        [InlineData("v" + ScreenTask.Constants.AppVersion, false)]
        [InlineData("v3.0.1", true)]
        [InlineData("v3.10", true)]
        public void UpdateCheck_FindsOnlyNewerReleases(string tag, bool newer)
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Releases = new ReleaseCheck(new FakeGitHub(address => Redirect(
                    address.AbsolutePath.EndsWith("/latest") && !address.AbsolutePath.StartsWith("/new/")
                        ? "https://github.com/new/name/releases/latest" : $"/new/name/releases/tag/{tag}")));
                var update = form.FindUpdateAsync().GetAwaiter().GetResult();
                Assert.Equal(newer, update != null);
                if (newer) Assert.Equal($"https://github.com/new/name/releases/tag/{tag}", update!.Value.Page.AbsoluteUri);
            });
        }

        [Theory]
        [InlineData("https://github.com/EslaMx7/ScreenTask/releases/tag/v9.1", true)]
        [InlineData("https://example.com/releases/tag/v9.1", false)]
        public async Task UpdateCheck_UsesTheApiWhenTheLinkChanges(string page, bool trusted)
        {
            // The link answers with a page instead of a redirect. The API moves once, as it does for a renamed repository.
            using var check = new ReleaseCheck(new FakeGitHub(address => address.Host == "github.com"
                ? new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                : address.AbsolutePath.StartsWith("/repositories/")
                    ? new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent($$"""{"tag_name":"v9.1","html_url":"{{page}}"}""") }
                    : Redirect("https://api.github.com/repositories/1/releases/latest")));
            if (trusted) Assert.Equal(("v9.1", new Uri(page)), await check.GetLatestAsync());
            else await Assert.ThrowsAsync<HttpRequestException>(() => check.GetLatestAsync());
        }

        [Fact]
        public async Task UpdateCheck_ReportsFailuresAndForeignLinks()
        {
            using var blocked = new ReleaseCheck(new FakeGitHub(_ => new HttpResponseMessage(System.Net.HttpStatusCode.Forbidden)));
            Assert.Contains("403", (await Assert.ThrowsAsync<HttpRequestException>(() => blocked.GetLatestAsync())).Message);
            using var foreign = new ReleaseCheck(new FakeGitHub(_ => Redirect("https://example.com/releases/tag/v99.0")));
            await Assert.ThrowsAsync<HttpRequestException>(() => foreign.GetLatestAsync());
            using var loop = new ReleaseCheck(new FakeGitHub(address => Redirect(address.AbsoluteUri)));
            await Assert.ThrowsAsync<HttpRequestException>(() => loop.GetLatestAsync());
        }

        [Fact]
        public void AppVersion_MatchesTheBuiltAssembly()
        {
            Assert.True(frmMain.TryParseNormalizedVersion(ScreenTask.Constants.AppVersion, out var shown));
            Assert.True(frmMain.TryParseNormalizedVersion(typeof(frmMain).Assembly.GetName().Version!.ToString(), out var built));
            Assert.Equal(built, shown);
        }

        [Fact]
        public void ThemeCards_SelectOneThemeAndFollowTheHeaderButton()
        {
            RunInSta(() =>
            {
                using var form = new frmMain();
                form.Show();
                FindControl<Button>(form, "settings")!.PerformClick();
                FindControl<Button>(form, "navAppearance")!.PerformClick();
                var light = FindControl<ThemeCard>(form, "themeLight")!;
                var dark = FindControl<ThemeCard>(form, "themeDark")!;
                void Check(bool expected)
                {
                    Assert.Equal(expected, form.CurrentSettings.DarkMode);
                    Assert.Equal(expected, dark.Checked);
                    Assert.Equal(!expected, light.Checked);
                }
                Assert.True(light.Visible && dark.Visible);
                Check(false);
                dark.PerformClick();
                Check(true);
                dark.PerformClick();
                Check(true);
                light.PerformClick();
                Check(false);
                FindControl<Button>(form, "theme")!.PerformClick();
                Check(true);
            });
        }

        [Theory]
        [InlineData("en")]
        [InlineData("ar")]
        [InlineData("de")]
        [InlineData("es")]
        [InlineData("fr")]
        [InlineData("zh-Hans")]
        [InlineData("zh-Hant")]
        public void OpenLink_FitsBesideCopyLinkAtMinimumSize(string culture)
        {
            RunInStaWithCulture(culture, () =>
            {
                using var form = new frmMain();
                form.Show();
                form.Size = form.MinimumSize;
                Task.Run(() => form.WebServer.StartAsync("127.0.0.1", 0)).GetAwaiter().GetResult();
                form.SyncPairingInfo();
                Application.DoEvents();
                Assert.True(form.btnLaunch.Visible && form.btnLaunch.Enabled);
                Assert.Equal(form.btnCopyUrl.Top, form.btnLaunch.Top);
                Assert.False(form.btnCopyUrl.Bounds.IntersectsWith(form.btnLaunch.Bounds));
                foreach (var button in new Button[] { form.btnCopyUrl, form.btnLaunch })
                {
                    Assert.True(button.Parent!.ClientRectangle.Contains(button.Bounds), button.Name);
                    Assert.True(TextRenderer.MeasureText(button.Text, button.Font).Width <= button.Width, $"{button.Name}: {button.Text}");
                }
                var state = FindControl<Label>(form, "state")!;
                var site = FindControl<Label>(form, "website")!;
                Assert.True(TextRenderer.MeasureText(site.Text, site.Font).Width <= site.Width, "website");
                // Reading order: website, state, viewers, theme, settings, menu at the far edge.
                Control[] order = [site, state, .. new[] { "viewerCount", "theme", "settings", "menu" }.Select(name => FindControl<Button>(form, name)!)];
                if (form.RightToLeft == RightToLeft.Yes) Array.Reverse(order);
                foreach (var (before, after) in order.Zip(order.Skip(1)))
                    Assert.True(before.Right <= after.Left, $"{before.Name} overlaps {after.Name}");
                Task.Run(() => form.WebServer.StopAsync()).GetAwaiter().GetResult();
            });
        }

        [Fact]
        public void TryParseNormalizedVersion_NormalizesShortAndLongVersionTags()
        {
            Assert.True(frmMain.TryParseNormalizedVersion("v2.0", out var v2Short));
            Assert.True(frmMain.TryParseNormalizedVersion("v2.0.0", out var v2Semantic));
            Assert.True(frmMain.TryParseNormalizedVersion("2.0.0.0", out var v2Assembly));
            Assert.Equal(v2Short, v2Semantic);
            Assert.Equal(v2Semantic, v2Assembly);
            Assert.False(v2Short > v2Semantic);

            Assert.True(frmMain.TryParseNormalizedVersion("v1.2", out var v12));
            Assert.True(v2Short > v12);

            Assert.True(frmMain.TryParseNormalizedVersion("v2.1", out var v21));
            Assert.True(v21 > v2Semantic);

            Assert.True(frmMain.TryParseNormalizedVersion("v2.0.1-rc1", out var v201));
            Assert.True(v201 > v2Semantic);
        }

        [Fact]
        public void MainForm_LanguageSelector_ListsAllLanguagesAndPersistsSelection()
        {
            RunInStaWithCulture("en", () =>
            {
                string tempSettingsFile = Path.Combine(Path.GetTempPath(), $"screentask_lang_ui_{Guid.NewGuid():N}.xml");
                try
                {
                    using (var form1 = new frmMain())
                    {
                        form1.SuppressModalDialogsForTesting = true;
                        form1.CustomSettingsFilePath = tempSettingsFile;
                        form1.Show();
                        form1.SelectTab(2);

                        Assert.NotNull(form1.comboLanguage);
                        Assert.Equal(8, form1.comboLanguage.Items.Count);
                        Assert.Equal("Auto (System)", form1.comboLanguage.Items[0]?.ToString());
                        Assert.Equal(0, form1.comboLanguage.SelectedIndex);
                        Assert.False(form1.lblLanguageRestartHint.Visible);

                        int zhHansIndex = form1.comboLanguage.Items.IndexOf("简体中文");
                        Assert.True(zhHansIndex > 0, "Language selector must include Simplified Chinese");
                        form1.comboLanguage.SelectedIndex = zhHansIndex;

                        Assert.Equal("zh-Hans", form1.CurrentSettings.Language);
                        Assert.True(form1.lblLanguageRestartHint.Visible);
                    }

                    Assert.Equal("zh-Hans", AppSettings.LoadStartupLanguage(tempSettingsFile));

                    using (var form2 = new frmMain())
                    {
                        form2.SuppressModalDialogsForTesting = true;
                        form2.CustomSettingsFilePath = tempSettingsFile;
                        form2.Show();

                        Assert.Equal("简体中文", form2.comboLanguage.SelectedItem?.ToString());
                        Assert.Equal("zh-Hans", form2.CurrentSettings.Language);
                    }
                }
                finally
                {
                    if (File.Exists(tempSettingsFile))
                    {
                        try { File.Delete(tempSettingsFile); } catch { }
                    }
                }
            });
        }

        [Theory]
        [InlineData("zh-Hans", "广播", "开始广播")]
        [InlineData("zh-Hant", "廣播", "開始廣播")]
        [InlineData("de", "Übertragung", "ÜBERTRAGUNG STARTEN")]
        public void MainForm_NonEnglishLtrLocales_RenderLocalizedUiAndStayLtr(
            string cultureCode,
            string expectedBroadcastTab,
            string expectedStartButtonFragment)
        {
            RunInStaWithCulture(cultureCode, () =>
            {
                using var form = new frmMain();
                form.SuppressModalDialogsForTesting = true;
                form.Show();

                Assert.Equal(expectedBroadcastTab, form.tabBroadcast.Text);
                Assert.Contains(expectedStartButtonFragment, form.btnStartServer.Text);
                Assert.Equal(RightToLeft.No, form.RightToLeft);
                Assert.False(form.RightToLeftLayout);
            });
        }

        [Fact]
        public void MainForm_ArabicLocale_AppliesRtlLayoutWhileKeepingLtrIslands()
        {
            RunInStaWithCulture("ar", () =>
            {
                using var form = new frmMain();
                form.SuppressModalDialogsForTesting = true;
                form.Show();

                Assert.Equal("البث", form.tabBroadcast.Text);
                Assert.Contains("بدء البث", form.btnStartServer.Text);
                Assert.Equal(RightToLeft.Yes, form.RightToLeft);
                Assert.True(form.RightToLeftLayout);
                Assert.True(form.tabControlMain.RightToLeftLayout);
                Assert.True(form.lvViewers.RightToLeftLayout);
                Assert.Equal(RightToLeft.Yes, form.trayContextMenu.RightToLeft);
                Assert.Equal(ContentAlignment.MiddleRight, form.StatusLabelServer.TextAlign);

                // Critical LTR islands must never mirror in Arabic
                Assert.Equal(RightToLeft.No, form.monitorPreview.RightToLeft);
                Assert.Equal(RightToLeft.No, form.picPairingQr.RightToLeft);
                Assert.Equal(RightToLeft.No, form.txtURL.RightToLeft);
                Assert.Equal(RightToLeft.No, form.txtPassword.RightToLeft);
                Assert.Equal(RightToLeft.No, form.comboIPs.RightToLeft);
                Assert.Equal(RightToLeft.No, form.txtLog.RightToLeft);

                var sources = new ICaptureSource[] { new ScreenCaptureSource(0) };
                using var picker = new SourceSelectionForm(sources, sources[0]);
                picker.Show();
                Assert.True(picker.RightToLeftLayout);
                Assert.True(picker.tabControlSources.RightToLeftLayout);
                Assert.Equal(RightToLeft.No, picker.DisplayCards[0].picThumbnail.RightToLeft);

                using var feedback = new FeedbackForm(form.BuildFeedbackDiagnosticsSnapshot(), FeedbackType.BugReport);
                feedback.Show();
                Assert.True(feedback.RightToLeftLayout);
                Assert.Equal(RightToLeft.No, feedback.txtDetails.RightToLeft);
                Assert.Equal(RightToLeft.No, feedback.txtDiagnostics.RightToLeft);
            });
        }

        private static void RunInSta(Action action)
        {
            RunInStaWithCulture("en", action);
        }

        private static void RunInStaWithCulture(string cultureCode, Action action)
        {
            Exception? ex = null;
            var previousDefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture;
            var thread = new Thread(() =>
            {
                var previousThreadUiCulture = Thread.CurrentThread.CurrentUICulture;
                try
                {
                    LocalizationService.ApplyCulture(cultureCode);
                    action();
                }
                catch (Exception e)
                {
                    ex = e;
                }
                finally
                {
                    Thread.CurrentThread.CurrentUICulture = previousThreadUiCulture;
                    CultureInfo.DefaultThreadCurrentUICulture = previousDefaultUiCulture;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (ex != null)
            {
                throw new TargetInvocationException(ex);
            }
        }

        private static T? FindControl<T>(Control parent, string? name) where T : Control
        {
            if (name != null && parent.Name == name && parent is T matchedDirect)
            {
                return matchedDirect;
            }

            foreach (Control child in parent.Controls)
            {
                if ((name == null || child.Name == name) && child is T match)
                {
                    return match;
                }
                var found = FindControl<T>(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private class DummyWebSocket : WebSocket
        {
            private WebSocketState _state = WebSocketState.Open;
            public override WebSocketCloseStatus? CloseStatus => WebSocketCloseStatus.NormalClosure;
            public override string? CloseStatusDescription => "Normal";
            public override WebSocketState State => _state;
            public override string? SubProtocol => null;
            public override void Abort() { _state = WebSocketState.Aborted; }
            public override Task CloseAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken)
            {
                _state = WebSocketState.Closed;
                return Task.CompletedTask;
            }
            public override Task CloseOutputAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken)
            {
                _state = WebSocketState.Closed;
                return Task.CompletedTask;
            }
            public override void Dispose() { }
            public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken)
            {
                return Task.FromResult(new WebSocketReceiveResult(0, WebSocketMessageType.Close, true));
            }
            public override Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken)
            {
                return Task.CompletedTask;
            }
        }
    }
}
