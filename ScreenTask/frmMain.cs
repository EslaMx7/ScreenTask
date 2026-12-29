using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Serialization;
using ScreenTask.Core.Audio;
using ScreenTask.Core.Capture;
using ScreenTask.Core.Network;
using ScreenTask.Core.Streaming;
using ScreenTask.Localization;
using ScreenTask.UI;
using ScreenTask.WebServer;

namespace ScreenTask
{
    public partial class frmMain : Form
    {
        private readonly StreamBroadcaster _broadcaster;
        private readonly ScreenCaptureEngine _captureEngine;
        private readonly EmbeddedWebServer _webServer;
        private List<NetworkAdapterInfo> _adapters = new();
        private readonly List<ICaptureSource> _captureSources = new();
        private List<AudioDeviceDescriptor> _audioDevices = new();
        private List<LanguageOption> _languageOptions = new();
        private string _startupLanguageCode = LocalizationService.CurrentLanguageCode;
        private AppSettings _currentSettings = new();

        private readonly System.Windows.Forms.Timer _statsTimer = new() { Interval = 1000 };
        private readonly System.Windows.Forms.Timer _deviceChangeTimer = new() { Interval = 600 };
        private readonly Stopwatch _uptimeStopwatch = new();
        private readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(5) };
        private const int WM_DEVICECHANGE = 0x0219;

        private bool _isExitingExplicitly;
        private bool _isLoadingSettings;
        private bool _isShuttingDown;
        private bool _isGracefulShutdownComplete;
        private bool _isExpandedPreview;
        private readonly CancellationTokenSource _testLifetime = new();
        internal readonly ComboBox comboTestMic = new WorkspaceCombo { Name = "comboTestMic", Dock = DockStyle.Top };
        internal Func<AudioDeviceDescriptor, Action<int>, Action<float>, CancellationToken, Task> RunMicTest { get; set; } = WasapiAudioCaptureService.TestMicrophoneAsync;
        private readonly string _instanceId = Guid.NewGuid().ToString("N");

        public StreamBroadcaster Broadcaster => _broadcaster;
        public EmbeddedWebServer WebServer => _webServer;
        public ScreenCaptureEngine CaptureEngine => _captureEngine;
        public int SelectedTabIndex => tabControlMain.SelectedIndex;

        public ICaptureSource? SelectedSource =>
            comboScreens.SelectedIndex >= 0 && comboScreens.SelectedIndex < _captureSources.Count
                ? _captureSources[comboScreens.SelectedIndex]
                : null;

        // Status Strip properties
        public StatusStrip StatusStrip => statusStripMain;
        public ToolStripStatusLabel StatusLabelServer => statusLabelServer;
        public ToolStripStatusLabel StatusLabelViewers => statusLabelViewers;
        public ToolStripStatusLabel StatusLabelFps => statusLabelFps;
        public ToolStripStatusLabel StatusLabelData => statusLabelData;
        public ToolStripStatusLabel StatusLabelUptime => statusLabelUptime;
        public ToolStripStatusLabel StatusLabelAudio => statusLabelAudio;
        public ToolStripStatusLabel StatusLabelCopyright => statusLabelCopyright;

        public bool SuppressModalDialogsForTesting { get; set; }
        public AppSettings CurrentSettings => _currentSettings;
        public string? CustomSettingsFilePath { get; set; }

        public frmMain()
        {
            InitializeComponent();
            comboTestMic.SelectedIndexChanged += (_, _) =>
            {
                btnTestMic.Enabled = comboTestMic.Enabled && comboTestMic.SelectedIndex >= 0;
                toolTipMain.SetToolTip(comboTestMic, comboTestMic.SelectedItem?.ToString());
                UpdateDiagnosticInfo();
            };
            comboTestMic.AccessibleName = LocalizationService.Get(StringKeys.TestInput);
            tableDiagFirewall.Controls.Add(comboTestMic, 0, 1);
            Disposed += (_, _) =>
            {
                _testLifetime.Cancel();
                _testLifetime.Dispose();
            };

            _broadcaster = new StreamBroadcaster(80);
            _captureEngine = new ScreenCaptureEngine(_broadcaster);
            _webServer = new EmbeddedWebServer(_broadcaster, _captureEngine);

            _statsTimer.Tick += OnStatsTimerTick;
            _deviceChangeTimer.Tick += (s, e) =>
            {
                _deviceChangeTimer.Stop();
                try
                {
                    PopulateAudioDevices();
                    PopulateNetworkAdapters();
                    Log("Hardware change detected: refreshed audio and network devices.");
                }
                catch { }
            };

            WireEvents();
            WireMenuEvents();
            InitializeTrayContextMenu();
            PopulateLanguageSelector();
            ApplyLocalization();
            LocalizationService.ApplyFormDirection(this, monitorPreview, picPairingQr, txtURL, txtPassword, comboIPs, txtLog);
            InitializeWorkspace();
        }

        private void PopulateLanguageSelector()
        {
            bool previousLoadingState = _isLoadingSettings;
            _isLoadingSettings = true;
            try
            {
                _startupLanguageCode = LocalizationService.CurrentLanguageCode;
                _languageOptions = LocalizationService.BuildSelectorOptions().ToList();
                comboLanguage.Items.Clear();
                foreach (var option in _languageOptions)
                {
                    comboLanguage.Items.Add(option.NativeName);
                }

                if (comboLanguage.Items.Count > 0)
                {
                    comboLanguage.SelectedIndex = 0;
                }
            }
            finally
            {
                _isLoadingSettings = previousLoadingState;
            }
        }

        private void ApplyLocalization()
        {
            bool previousLoadingState = _isLoadingSettings;
            _isLoadingSettings = true;
            try
            {
                // Menu bar
                menuFile.Text = LocalizationService.Get(StringKeys.MenuFile);
                menuFileToggleBroadcast.Text = _webServer.IsRunning
                    ? LocalizationService.Get(StringKeys.MenuFileStopBroadcast)
                    : LocalizationService.Get(StringKeys.MenuFileStartBroadcast);
                menuFileCopyLink.Text = LocalizationService.Get(StringKeys.MenuFileCopyLink);
                menuFileOpenBrowser.Text = LocalizationService.Get(StringKeys.MenuFileOpenBrowser);
                menuFileExit.Text = LocalizationService.Get(StringKeys.MenuFileExit);

                menuView.Text = LocalizationService.Get(StringKeys.MenuView);
                menuViewBroadcast.Text = LocalizationService.Get(StringKeys.MenuViewBroadcast);
                menuViewViewers.Text = LocalizationService.Get(StringKeys.MenuViewViewers);
                menuViewSettings.Text = LocalizationService.Get(StringKeys.MenuViewSettings);

                menuCapture.Text = LocalizationService.Get(StringKeys.MenuCapture);
                menuCapturePickSource.Text = LocalizationService.Get(StringKeys.MenuCapturePickSource);
                menuCaptureRefreshSources.Text = LocalizationService.Get(StringKeys.MenuCaptureRefreshSources);
                menuCaptureShowMouse.Text = LocalizationService.Get(StringKeys.MenuCaptureShowMouse);
                menuCaptureEnableAudio.Text = LocalizationService.Get(StringKeys.MenuCaptureEnableAudio);

                menuNetwork.Text = LocalizationService.Get(StringKeys.MenuNetwork);
                menuNetworkRefreshAdapters.Text = LocalizationService.Get(StringKeys.MenuNetworkRefreshAdapters);
                menuNetworkFirewallRule.Text = LocalizationService.Get(StringKeys.MenuNetworkFirewallRule);
                menuNetworkPinProtection.Text = LocalizationService.Get(StringKeys.MenuNetworkPinProtection);
                menuNetworkGenPin.Text = LocalizationService.Get(StringKeys.MenuNetworkGenPin);
                menuNetworkCopyPin.Text = LocalizationService.Get(StringKeys.MenuNetworkCopyPin);

                menuHelp.Text = LocalizationService.Get(StringKeys.MenuHelp);
                menuHelpReportBug.Text = LocalizationService.Get(StringKeys.MenuHelpReportBug);
                menuHelpRequestFeature.Text = LocalizationService.Get(StringKeys.MenuHelpRequestFeature);
                menuHelpCheckUpdates.Text = LocalizationService.Get(StringKeys.MenuHelpCheckUpdates);
                menuHelpWebsite.Text = LocalizationService.Get(StringKeys.MenuHelpWebsite);
                menuHelpGitHub.Text = LocalizationService.Get(StringKeys.MenuHelpGitHub);
                menuHelpBuyMeCoffee.Text = LocalizationService.Get(StringKeys.MenuHelpBuyMeCoffee);
                menuHelpAbout.Text = LocalizationService.Format(StringKeys.MenuHelpAbout, Constants.AppDisplayName);

                menuFeedbackQuick.Text = LocalizationService.Get(StringKeys.MenuFeedbackQuick);
                menuFeedbackQuick.ToolTipText = LocalizationService.Format(StringKeys.MenuFeedbackQuickTooltip, Constants.SupportEmail);

                // Tabs
                tabBroadcast.Text = LocalizationService.Get(StringKeys.TabBroadcast);
                tabViewers.Text = LocalizationService.Format(StringKeys.TabViewersFormat, _broadcaster.ConnectedSessions.Count);
                tabSettings.Text = LocalizationService.Get(StringKeys.TabSettings);

                // Broadcast tab
                lblSource.Text = LocalizationService.Get(StringKeys.LblSource);
                btnSwitchSource.Text = LocalizationService.Get(StringKeys.BtnSwitchSource);
                cbCaptureMouse.Text = LocalizationService.Get(StringKeys.CbCaptureMouse);
                cbAudio.Text = LocalizationService.Get(StringKeys.CbAudio);
                btnPopout.Text = _isExpandedPreview
                    ? LocalizationService.Get(StringKeys.BtnNormalView)
                    : LocalizationService.Get(StringKeys.BtnExpandPreview);

                btnStartServer.Text = _webServer.IsRunning
                    ? LocalizationService.Get(StringKeys.BtnStopBroadcast)
                    : LocalizationService.Get(StringKeys.BtnStartBroadcast);
                btnFreeze.Text = _captureEngine.IsFrozen
                    ? LocalizationService.Get(StringKeys.BtnResumeScreen)
                    : LocalizationService.Get(StringKeys.BtnFreezeScreen);
                btnQuickMute.Text = cbAudio.Checked
                    ? LocalizationService.Get(StringKeys.BtnMuteAudio)
                    : LocalizationService.Get(StringKeys.BtnUnmuteAudio);
                lblAudioDevice.Text = LocalizationService.Get(StringKeys.LblAudioDevice);
                lblAudioMeterText.Text = cbAudio.Checked
                    ? LocalizationService.Get(StringKeys.LblVolumeSilent)
                    : LocalizationService.Get(StringKeys.LblVolumeMuted);
                monitorPreview.IsLive = _webServer.IsRunning;
                monitorPreview.AudioInfoText = cbAudio.Checked
                    ? LocalizationService.Get(StringKeys.PreviewAudioActive)
                    : LocalizationService.Get(StringKeys.PreviewAudioMuted);

                lblAdapter.Text = LocalizationService.Get(StringKeys.LblAdapter);
                lblUrl.Text = LocalizationService.Get(StringKeys.LblUrl);
                btnCopyUrl.Text = LocalizationService.Get(StringKeys.BtnCopy);
                btnLaunch.Text = LocalizationService.Get(StringKeys.BtnOpen);
                cbPrivate.Text = LocalizationService.Get(StringKeys.CbPrivate);
                btnGenPin.Text = LocalizationService.Get(StringKeys.BtnGenPin);
                btnCopyPin.Text = LocalizationService.Get(StringKeys.BtnCopy);
                toolTipMain.SetToolTip(picPairingQr, LocalizationService.Get(StringKeys.TooltipQrEnlarge));

                // Connected Viewers tab
                grpViewerFleet.Text = LocalizationService.Get(StringKeys.GrpViewerFleet);
                btnMuteSelectedViewer.Text = LocalizationService.Get(StringKeys.BtnMuteUnmute);
                btnKickSelectedViewer.Text = LocalizationService.Get(StringKeys.BtnKickViewer);
                colDevice.Text = LocalizationService.Get(StringKeys.ColDevice);
                colIp.Text = LocalizationService.Get(StringKeys.ColIp);
                colBrowser.Text = LocalizationService.Get(StringKeys.ColBrowser);
                colMode.Text = LocalizationService.Get(StringKeys.ColMode);
                colRtt.Text = LocalizationService.Get(StringKeys.ColLatency);
                colUptime.Text = LocalizationService.Get(StringKeys.ColConnected);
                colAudio.Text = LocalizationService.Get(StringKeys.ColAudio);
                FitViewerHeadings();
                grpAnnouncement.Text = LocalizationService.Get(StringKeys.GrpAnnouncement);
                txtAnnouncement.PlaceholderText = LocalizationService.Get(StringKeys.AnnouncementPlaceholder);
                btnSendAnnouncement.Text = LocalizationService.Get(StringKeys.BtnSendAnnouncement);
                lblAnnouncementStatus.Text = LocalizationService.Get(StringKeys.AnnouncementHint);

                // Settings & Logs tab
                grpQualityStartup.Text = LocalizationService.Get(StringKeys.GrpQualityStartup);
                lblFpsDesc.Text = LocalizationService.Get(StringKeys.LblFpsDesc);
                int prevFpsIdx = comboFps.SelectedIndex;
                comboFps.Items.Clear();
                comboFps.Items.AddRange(new object[]
                {
                    LocalizationService.Get(StringKeys.FpsOption15),
                    LocalizationService.Get(StringKeys.FpsOption30),
                    LocalizationService.Get(StringKeys.FpsOption60)
                });
                if (prevFpsIdx >= 0 && prevFpsIdx < comboFps.Items.Count)
                {
                    comboFps.SelectedIndex = prevFpsIdx;
                }
                lblQualityDesc.Text = LocalizationService.Get(StringKeys.LblQualityDesc);
                lblLanguageDesc.Text = LocalizationService.Get(StringKeys.LblLanguageDesc);
                lblLanguageRestartHint.Text = LocalizationService.Get(StringKeys.LanguageRestartHint);
                cbAutoStart.Text = LocalizationService.Get(StringKeys.CbAutoStart);
                cbMiniStart.Text = LocalizationService.Get(StringKeys.CbMiniStart);
                cbCloseToTray.Text = LocalizationService.Get(StringKeys.CbCloseToTray);

                grpDiagnosticsFirewall.Text = LocalizationService.Get(StringKeys.GrpDiagnosticsFirewall);
                lblAudioDiagInfo.Text = LocalizationService.Get(StringKeys.AudioDiagReady);
                btnTestSpeaker.Text = LocalizationService.Get(StringKeys.BtnTestSpeaker);
                btnTestMic.Text = LocalizationService.Get(StringKeys.BtnTestMic);
                lblFirewallDesc.Text = LocalizationService.Get(StringKeys.LblFirewallDesc);
                btnFirewallRule.Text = LocalizationService.Get(StringKeys.BtnFirewallRule);

                grpLogs.Text = LocalizationService.Get(StringKeys.GrpLogs);
                btnCopyLog.Text = LocalizationService.Get(StringKeys.BtnCopyLog);
                btnClearLog.Text = LocalizationService.Get(StringKeys.BtnClearLog);
                btnReportIssue.Text = LocalizationService.Get(StringKeys.BtnReportIssue);

                // Status strip & tray direction
                bool isRtl = LocalizationService.IsRightToLeft();
                statusLabelServer.Text = LocalizationService.Get(StringKeys.StatusReady);
                statusLabelServer.TextAlign = isRtl ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;
                statusLabelViewers.Text = LocalizationService.Format(StringKeys.StatusViewersPlural, 0);
                statusLabelViewers.ToolTipText = LocalizationService.Get(StringKeys.StatusViewersTooltip);
                statusLabelAudio.Text = cbAudio.Checked
                    ? LocalizationService.Get(StringKeys.StatusAudioOn)
                    : LocalizationService.Get(StringKeys.StatusAudioOff);
                statusLabelCopyright.ToolTipText = LocalizationService.Format(StringKeys.StatusCopyrightTooltip, Constants.AppDisplayName);
                trayContextMenu.RightToLeft = isRtl ? RightToLeft.Yes : RightToLeft.No;
            }
            finally
            {
                _isLoadingSettings = previousLoadingState;
            }
        }

        private void WireEvents()
        {
            Load += frmMain_Load;
            FormClosing += frmMain_FormClosing;
            Resize += frmMain_Resize;

            tabControlMain.SelectedIndexChanged += (s, e) =>
            {
                if (tabControlMain.SelectedIndex == 1)
                {
                    SyncFleetMetrics();
                    RefreshViewerList();
                }
                else if (tabControlMain.SelectedIndex == 2)
                {
                    UpdateQualityLabel();
                    UpdateDiagnosticInfo();
                }
            };

            // Broadcaster session events
            _broadcaster.SessionConnected += session =>
            {
                if (IsHandleCreated && !IsDisposed)
                {
                    try
                    {
                        BeginInvoke(() =>
                        {
                            SyncFleetMetrics();
                            RefreshViewerList();
                        });
                    }
                    catch { }
                }
            };

            _broadcaster.SessionDisconnected += id =>
            {
                if (IsHandleCreated && !IsDisposed)
                {
                    try
                    {
                        BeginInvoke(() =>
                        {
                            SyncFleetMetrics();
                            RefreshViewerList();
                        });
                    }
                    catch { }
                }
            };

            _broadcaster.SessionUpdated += session =>
            {
                if (IsHandleCreated && !IsDisposed)
                {
                    try
                    {
                        BeginInvoke(() =>
                        {
                            SyncFleetMetrics();
                            UpdateViewerListItem(session);
                        });
                    }
                    catch { }
                }
            };

            // Broadcast Tab Controls
            btnStartServer.Click += btnStartServer_Click;
            btnFreeze.Click += btnFreeze_Click;
            btnQuickMute.Click += (s, e) => cbAudio.Checked = !cbAudio.Checked;
            btnPopout.Click += (s, e) => ToggleExpandPreview();
            btnSwitchSource.Click += (s, e) => ShowVisualSourcePicker();
            comboScreens.SelectedIndexChanged += comboScreens_SelectedIndexChanged;
            btnRefreshScreens.Click += btnRefreshScreens_Click;
            cbCaptureMouse.CheckedChanged += cbCaptureMouse_CheckedChanged;
            cbAudio.CheckedChanged += cbAudio_CheckedChanged;
            comboAudioDevices.SelectedIndexChanged += comboAudioDevices_SelectedIndexChanged;
            btnRefreshAudio.Click += btnRefreshAudio_Click;

            // Network & PIN Controls
            comboIPs.SelectedIndexChanged += (s, e) =>
            {
                SyncPairingInfo();
                SaveSettings();
            };
            numPort.ValueChanged += (s, e) =>
            {
                SyncPairingInfo();
                SaveSettings();
            };
            btnRefreshIPs.Click += btnRefreshIPs_Click;
            btnCopyUrl.Click += btnCopyUrl_Click;
            btnLaunch.Click += btnLaunch_Click;
            cbPrivate.CheckedChanged += cbPrivate_CheckedChanged;
            txtPassword.TextChanged += txtPassword_TextChanged;
            txtPassword.Leave += (_, _) => RestoreActivePin();
            btnGenPin.Click += btnGenPin_Click;
            btnCopyPin.Click += btnCopyPin_Click;
            picPairingQr.Click += (s, e) => ShowQrPopupDialog();
            toolTipMain.SetToolTip(picPairingQr, "Click to enlarge QR code for room or projector scanning");

            // Connected Viewers Tab Controls
            lvViewers.SelectedIndexChanged += (s, e) => UpdateViewerActionButtons();
            btnMuteSelectedViewer.Click += btnMuteSelectedViewer_Click;
            btnKickSelectedViewer.Click += btnKickSelectedViewer_Click;
            btnSendAnnouncement.Click += btnSendAnnouncement_Click;
            txtAnnouncement.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    e.Handled = true;
                    btnSendAnnouncement.PerformClick();
                }
            };

            // Settings & Logs Tab Controls
            comboFps.SelectedIndexChanged += comboFps_SelectedIndexChanged;
            qualitySlider.Scroll += qualitySlider_Scroll;
            comboLanguage.SelectedIndexChanged += comboLanguage_SelectedIndexChanged;
            cbAutoStart.CheckedChanged += (s, e) => SaveSettings();
            cbMiniStart.CheckedChanged += (s, e) => SaveSettings();
            cbCloseToTray.CheckedChanged += (s, e) => SaveSettings();
            btnTestSpeaker.Click += btnTestSpeaker_Click;
            btnTestMic.Click += btnTestMic_Click;
            btnFirewallRule.Click += btnFirewallRule_Click;
            btnClearLog.Click += (s, e) => txtLog.Clear();
            btnCopyLog.Click += btnCopyLog_Click;
            btnReportIssue.Click += (s, e) => ShowFeedbackDialog(FeedbackType.BugReport);

            // Live Preview & VU Meter
            _captureEngine.PreviewFrameAvailable += bmp =>
            {
                monitorPreview.UpdatePreview(bmp);
            };

            _captureEngine.AudioService.AudioLevelChanged += level =>
            {
                if (pbAudioMeter.IsHandleCreated && !pbAudioMeter.IsDisposed)
                {
                    try
                    {
                        pbAudioMeter.BeginInvoke(() =>
                        {
                            int val = Math.Clamp((int)(level * 100), 0, 100);
                            pbAudioMeter.Value = val;
                            if (val > 0)
                            {
                                int db = (int)(20 * Math.Log10(Math.Max(level, 0.001f)));
                                lblAudioMeterText.Text = LocalizationService.Format(StringKeys.LblVolumeDbFormat, db);
                            }
                            else
                            {
                                lblAudioMeterText.Text = cbAudio.Checked
                                    ? LocalizationService.Get(StringKeys.LblVolumeSilent)
                                    : LocalizationService.Get(StringKeys.LblVolumeMuted);
                            }
                        });
                    }
                    catch { }
                }
            };

            statusLabelViewers.Click += (s, e) => SelectTab(1);
            statusLabelCopyright.Click += statusLabelCopyright_Click;
            appNotify.Click += appNotify_Click;
            appNotify.MouseDoubleClick += (s, e) => RestoreFromTray();
        }

        private void WireMenuEvents()
        {
            menuFileToggleBroadcast.Click += btnStartServer_Click;
            menuFileCopyLink.Click += btnCopyUrl_Click;
            menuFileOpenBrowser.Click += btnLaunch_Click;
            menuFileExit.Click += (s, e) =>
            {
                _isExitingExplicitly = true;
                Close();
            };

            menuViewBroadcast.Click += (s, e) => GoHome();
            menuViewViewers.Click += (s, e) => SelectTab(1);
            menuViewSettings.Click += (s, e) => SelectTab(2);

            menuCapturePickSource.Click += (s, e) => ShowVisualSourcePicker();
            menuCaptureRefreshSources.Click += btnRefreshScreens_Click;
            menuCaptureShowMouse.Click += (s, e) => cbCaptureMouse.Checked = menuCaptureShowMouse.Checked;
            menuCaptureEnableAudio.Click += (s, e) => cbAudio.Checked = menuCaptureEnableAudio.Checked;

            menuNetworkRefreshAdapters.Click += btnRefreshIPs_Click;
            menuNetworkFirewallRule.Click += btnFirewallRule_Click;
            menuNetworkPinProtection.Click += (s, e) => cbPrivate.Checked = menuNetworkPinProtection.Checked;
            menuNetworkGenPin.Click += btnGenPin_Click;
            menuNetworkCopyPin.Click += btnCopyPin_Click;

            menuHelpReportBug.Click += (s, e) => ShowFeedbackDialog(FeedbackType.BugReport);
            menuHelpRequestFeature.Click += (s, e) => ShowFeedbackDialog(FeedbackType.FeatureRequest);
            menuFeedbackQuick.Click += (s, e) => ShowFeedbackDialog(FeedbackType.BugReport);
            menuHelpCheckUpdates.Click += async (s, e) => await CheckForUpdatesAsync(manualCheck: true);
            menuHelpWebsite.Click += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo(Constants.WebsiteUrl) { UseShellExecute = true }); } catch { }
            };
            menuHelpGitHub.Click += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo(Constants.GitHubUrl) { UseShellExecute = true }); } catch { }
            };
            menuHelpBuyMeCoffee.Click += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo(Constants.BuyMeACoffeeUrl) { UseShellExecute = true }); } catch { }
            };
            menuHelpAbout.Click += (s, e) => Navigate(Category.About);

            menuStripMain.MenuActivate += (s, e) => UpdateMenuStripState();
        }

        internal void UpdateMenuStripState()
        {
            bool isLive = _webServer.IsRunning;

            menuFileToggleBroadcast.Text = isLive
                ? LocalizationService.Get(StringKeys.MenuFileStopBroadcast)
                : LocalizationService.Get(StringKeys.MenuFileStartBroadcast);
            menuFileCopyLink.Enabled = menuFileOpenBrowser.Enabled = InvitationAvailable;
            menuNetworkRefreshAdapters.Enabled = !isLive;

            menuCaptureShowMouse.Checked = cbCaptureMouse.Checked;
            menuCaptureEnableAudio.Checked = cbAudio.Checked;

            menuNetworkPinProtection.Checked = cbPrivate.Checked;
            menuNetworkGenPin.Enabled = cbPrivate.Checked;
            menuNetworkCopyPin.Enabled = cbPrivate.Checked && !string.IsNullOrWhiteSpace(txtPassword.Text);
        }

        private void InitializeTrayContextMenu()
        {
            trayContextMenu.Items.Clear();
            trayContextMenu.RightToLeft = LocalizationService.IsRightToLeft() ? RightToLeft.Yes : RightToLeft.No;

            var header = new ToolStripMenuItem(Constants.AppDisplayName) { Enabled = false };
            var itemToggle = new ToolStripMenuItem(LocalizationService.Get(StringKeys.MenuFileStartBroadcast), null, btnStartServer_Click);
            var itemMute = new ToolStripMenuItem(LocalizationService.Get(StringKeys.BtnUnmuteAudio), null, (s, e) => cbAudio.Checked = !cbAudio.Checked);
            var itemCopy = new ToolStripMenuItem(LocalizationService.Get(StringKeys.MenuFileCopyLink), null, btnCopyUrl_Click);
            var itemOpen = new ToolStripMenuItem(LocalizationService.Get(StringKeys.MenuFileOpenBrowser), null, btnLaunch_Click);
            var itemFeedback = new ToolStripMenuItem(LocalizationService.Get(StringKeys.TrayFeedback), null, (s, e) =>
            {
                RestoreFromTray();
                ShowFeedbackDialog(FeedbackType.BugReport);
            });
            var itemRestore = new ToolStripMenuItem(LocalizationService.Get(StringKeys.TrayOpenApp), null, (s, e) => RestoreFromTray());
            var itemExit = new ToolStripMenuItem(LocalizationService.Get(StringKeys.TrayExitApp), null, (s, e) =>
            {
                _isExitingExplicitly = true;
                Close();
            });

            trayContextMenu.Items.AddRange(new ToolStripItem[]
            {
                header,
                new ToolStripSeparator(),
                itemToggle,
                itemMute,
                itemCopy,
                itemOpen,
                new ToolStripSeparator(),
                itemFeedback,
                itemRestore,
                itemExit
            });

            trayContextMenu.Opening += (s, e) =>
            {
                itemCopy.Enabled = itemOpen.Enabled = InvitationAvailable;
                header.Text = _webServer.IsRunning
                    ? LocalizationService.Format(StringKeys.TrayHeaderLive, Constants.AppDisplayName)
                    : LocalizationService.Format(StringKeys.TrayHeaderReady, Constants.AppDisplayName);
                itemToggle.Text = _webServer.IsRunning
                    ? LocalizationService.Get(StringKeys.MenuFileStopBroadcast)
                    : LocalizationService.Get(StringKeys.MenuFileStartBroadcast);
                itemMute.Text = cbAudio.Checked
                    ? LocalizationService.Get(StringKeys.BtnMuteAudio)
                    : LocalizationService.Get(StringKeys.BtnUnmuteAudio);
            };
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_DEVICECHANGE)
            {
                _deviceChangeTimer.Stop();
                _deviceChangeTimer.Start();
            }
        }

        private void frmMain_Load(object? sender, EventArgs e)
        {
            _isLoadingSettings = true;
            try
            {
                PopulateNetworkAdapters();
                PopulateCaptureSources();
                PopulateAudioDevices();
                LoadSettings();
                cbAudio_CheckedChanged(this, EventArgs.Empty);
                cbPrivate_CheckedChanged(this, EventArgs.Empty);
                SyncPairingInfo();
                SyncFleetMetrics();
                RefreshViewerList();
                UpdateDiagnosticInfo();
            }
            finally
            {
                _isLoadingSettings = false;
            }

            statusLabelServer.Text = LocalizationService.Get(StringKeys.StatusReady);
            statusLabelViewers.Text = LocalizationService.Format(StringKeys.StatusViewersPlural, 0);
            statusLabelFps.Text = "0 FPS";
            statusLabelData.Text = "0.0 MB";
            statusLabelUptime.Text = "00:00:00";
            statusLabelAudio.Text = cbAudio.Checked
                ? LocalizationService.Get(StringKeys.StatusAudioOn)
                : LocalizationService.Get(StringKeys.StatusAudioOff);
            statusLabelCopyright.Text = "© 2014-2026 Eslam Hamouda";

            if (_currentSettings.IsStartMinimizedEnabled)
            {
                WindowState = FormWindowState.Minimized;
            }

            if (_currentSettings.IsAutoStartServerEnabled)
            {
                btnStartServer_Click(this, EventArgs.Empty);
            }

            if (!SuppressModalDialogsForTesting)
            {
                _ = CheckForUpdatesAsync();
            }
            ApplyWorkspaceTheme();
            RefreshWorkspace();
            Log($"{Constants.AppDisplayName} initialized. Ready.");
        }

        public void SelectTab(int index)
        {
            if (index >= 0 && index < tabControlMain.TabPages.Count)
            {
                tabControlMain.SelectedIndex = index;
            }
        }

        public void OpenView(int index)
        {
            SelectTab(index);
        }

        private void ToggleExpandPreview()
        {
            _isExpandedPreview = !_isExpandedPreview;
            btnPopout.Text = LocalizationService.Get(_isExpandedPreview ? StringKeys.BtnNormalView : StringKeys.BtnExpandPreview);
            LayoutWorkspace();
            RefreshWorkspace();
        }

        // ═════════════════════════════════════════════════════════════════
        // Visual Source Picker Dialog
        // ═════════════════════════════════════════════════════════════════

        public void ShowVisualSourcePicker()
        {
            PopulateCaptureSources();
            using var dialog = new SourceSelectionForm(
                _captureSources,
                SelectedSource,
                cbCaptureMouse.Checked,
                () =>
                {
                    PopulateCaptureSources();
                    return _captureSources;
                });

            dialog.btnSelect.Text = LocalizationService.Get(_webServer.IsRunning ? StringKeys.StudioSwitch : StringKeys.StudioSelect);
            _choosingSource = true;
            SyncPreviewTimer();
            DialogResult result;
            try { result = dialog.ShowDialog(this); }
            finally
            {
                _choosingSource = false;
                SyncPreviewTimer();
            }
            if (result == DialogResult.OK)
            {
                cbCaptureMouse.Checked = dialog.cbCaptureMouse.Checked;
                if (dialog.SelectedSource != null)
                {
                    int idx = _captureSources.FindIndex(s => s.Id == dialog.SelectedSource.Id);
                    if (idx >= 0)
                    {
                        comboScreens.SelectedIndex = idx;
                    }
                }
            }
        }

        // ═════════════════════════════════════════════════════════════════
        // Connected Viewers & Fleet Management (Tab 1)
        // ═════════════════════════════════════════════════════════════════

        public void SyncFleetMetrics()
        {
            int count = _broadcaster.ConnectedSessions.Count;
            double avgRtt = _broadcaster.AverageFleetLatencyMs;
            double dropPct = _broadcaster.FrameDropPercentage;

            tabViewers.Text = LocalizationService.Format(StringKeys.TabViewersFormat, count);
            statusLabelViewers.Text = LocalizationService.Format(
                count == 1 ? StringKeys.StatusViewersSingular : StringKeys.StatusViewersPlural,
                count);
            string rttStr = avgRtt > 0 ? $"{avgRtt:0.0} ms" : "<1.0 ms";
            lblFleetSummary.Text = count == 0 ? LocalizationService.Get(StringKeys.StudioEmpty) : LocalizationService.Format(
                count == 1 ? StringKeys.FleetSummarySingular : StringKeys.FleetSummaryPlural,
                count,
                rttStr,
                dropPct.ToString("0.0"));
        }

        public void RefreshViewerList()
        {
            RefreshViewerList(_broadcaster.ConnectedSessions);
        }

        public void RefreshViewerList(IReadOnlyCollection<ViewerSession> sessions)
        {
            if (InvokeRequired)
            {
                try { BeginInvoke(() => RefreshViewerList(sessions)); } catch { }
                return;
            }

            string? selectedId = lvViewers.SelectedItems.Count > 0
                ? lvViewers.SelectedItems[0].Tag as string
                : null;

            lvViewers.BeginUpdate();
            lvViewers.Items.Clear();

            foreach (var session in sessions)
            {
                var item = new ListViewItem($"{session.DeviceIcon} {session.DeviceName}")
                {
                    Tag = session.Id
                };
                item.SubItems.Add(session.RemoteIp);
                item.SubItems.Add(session.BrowserName);
                item.SubItems.Add(session.ViewMode);
                item.SubItems.Add(session.RttMs > 0 ? $"{session.RttMs:0} ms" : "<1 ms");
                item.SubItems.Add(session.FormattedUptime);
                item.SubItems.Add(session.IsAudioMuted
                    ? LocalizationService.Get(StringKeys.ViewerAudioMuted)
                    : LocalizationService.Get(StringKeys.ViewerAudioActive));

                if (selectedId != null && session.Id == selectedId)
                {
                    item.Selected = true;
                }

                lvViewers.Items.Add(item);
            }

            if (lvViewers.Items.Count > 0 && lvViewers.SelectedItems.Count == 0)
            {
                lvViewers.Items[0].Selected = true;
            }

            lvViewers.EndUpdate();
            SyncRows(sessions);
            UpdateViewerActionButtons();
            SyncFleetMetrics();
        }

        private void UpdateViewerListItem(ViewerSession session)
        {
            foreach (ListViewItem item in lvViewers.Items)
            {
                if (item.Tag as string == session.Id)
                {
                    item.SubItems[3].Text = session.ViewMode;
                    item.SubItems[4].Text = session.RttMs > 0 ? $"{session.RttMs:0} ms" : "<1 ms";
                    item.SubItems[5].Text = session.FormattedUptime;
                    item.SubItems[6].Text = session.IsAudioMuted
                        ? LocalizationService.Get(StringKeys.ViewerAudioMuted)
                        : LocalizationService.Get(StringKeys.ViewerAudioActive);
                    break;
                }
            }
            UpdateViewerActionButtons();
            SyncRows(_broadcaster.ConnectedSessions);
        }

        private void UpdateViewerActionButtons()
        {
            bool hasSelection = lvViewers.SelectedItems.Count > 0;
            btnMuteSelectedViewer.Enabled = hasSelection;
            btnKickSelectedViewer.Enabled = hasSelection;

            if (hasSelection && lvViewers.SelectedItems[0].Tag is string id)
            {
                var session = _broadcaster.ConnectedSessions.FirstOrDefault(s => s.Id == id);
                if (session != null)
                {
                    btnMuteSelectedViewer.Text = session.IsAudioMuted
                        ? LocalizationService.Get(StringKeys.BtnUnmuteAudio)
                        : LocalizationService.Get(StringKeys.BtnMuteAudio);
                }
            }
            else
            {
                btnMuteSelectedViewer.Text = LocalizationService.Get(StringKeys.BtnMuteUnmute);
            }
        }

        private void btnMuteSelectedViewer_Click(object? sender, EventArgs e)
        {
            if (lvViewers.SelectedItems.Count == 0 || lvViewers.SelectedItems[0].Tag is not string id) return;
            var session = _broadcaster.ConnectedSessions.FirstOrDefault(s => s.Id == id);
            if (session == null) return;

            bool newMuted = !session.IsAudioMuted;
            _broadcaster.SetClientAudioMuted(id, newMuted);
            UpdateViewerListItem(session);
        }

        private async void btnKickSelectedViewer_Click(object? sender, EventArgs e)
        {
            if (lvViewers.SelectedItems.Count == 0 || lvViewers.SelectedItems[0].Tag is not string id) return;
            await _broadcaster.KickClientAsync(id);
            Log($"Disconnected viewer session: {id}");
            RefreshViewerList();
        }

        private async void btnSendAnnouncement_Click(object? sender, EventArgs e)
        {
            var msg = txtAnnouncement.Text.Trim();
            if (string.IsNullOrEmpty(msg)) return;

            int clientCount = _broadcaster.ConnectedClientsCount;
            if (clientCount > 0)
            {
                int notified = await _broadcaster.BroadcastAnnouncementAsync(msg);
                Log($"Broadcast announcement dispatched to {notified} viewer(s): \"{msg}\"");
                SetAnnouncementStatus(
                    LocalizationService.Format(StringKeys.AnnouncementDispatched, notified, DateTime.Now.ToString("HH:mm:ss")),
                    clearInput: true);
            }
            else
            {
                SetAnnouncementStatus(LocalizationService.Get(StringKeys.AnnouncementNoViewers), clearInput: false);
            }
        }

        public void SetAnnouncementStatus(string statusText, bool clearInput = false)
        {
            lblAnnouncementStatus.Text = statusText;
            if (clearInput) txtAnnouncement.Clear();
        }

        private bool LocalAddress => System.Net.IPAddress.TryParse(_webServer.HostIp, out var ip) && System.Net.IPAddress.IsLoopback(ip);
        private bool InvitationAvailable => _webServer.IsRunning && btnStartServer.Enabled && txtURL.TextLength > 0;

        public void SyncPairingInfo()
        {
            string url = _webServer.IsRunning && btnStartServer.Enabled ? _webServer.ServerUrl : "";
            if (url != txtURL.Text || url.Length == 0)
            {
                txtURL.Text = url;
                picPairingQr.Image?.Dispose();
                picPairingQr.Image = null;
                btnCopyUrl.Text = LocalizationService.Get(StringKeys.BtnCopy);
            }
            if (url.Length > 0 && !LocalAddress && picPairingQr.Image == null)
            {
                try { picPairingQr.Image = QrCodeHelper.GenerateQrCodeBitmap(url, 4); }
                catch (Exception ex) { Log($"QR code unavailable: {ex.Message}"); }
            }
            UpdateMenuStripState();
            SyncPreviewTimer();
            RefreshWorkspace();
            LayoutWorkspace();
        }

        internal void ShowQrPopupDialog()
        {
            if (!InvitationAvailable || LocalAddress) return;
            string url = txtURL.Text;
            using var qrForm = new Form
            {
                Text = LocalizationService.Format(StringKeys.DialogQrTitle, Constants.AppDisplayName),
                ClientSize = new Size(LogicalToDeviceUnits(430), LogicalToDeviceUnits(514)),
                MinimumSize = new Size(400, 460),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowIcon = false,
                Font = new Font("Segoe UI", 9F)
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(20)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            using var qrBitmap = QrCodeHelper.GenerateQrCodeBitmap(url, 10);
            qrForm.KeyPreview = true;
            qrForm.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) qrForm.Close(); };
            var picLargeQr = new UI.PairingCode
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                SizeMode = PictureBoxSizeMode.Zoom,
                Image = qrBitmap
            };

            var lblLargeUrl = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 13F, FontStyle.Bold),
                Margin = new Padding(0, 14, 0, 4),
                Text = url
            };

            string pinText = cbPrivate.Checked && !string.IsNullOrWhiteSpace(txtPassword.Text)
                ? LocalizationService.Format(StringKeys.DialogQrPin, _webServer.PinCode)
                : LocalizationService.Get(StringKeys.DialogQrHint);

            var lblSubInfo = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 10F, cbPrivate.Checked ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = cbPrivate.Checked ? Color.FromArgb(20, 90, 170) : SystemColors.GrayText,
                Margin = new Padding(0, 2, 0, 14),
                Text = pinText
            };

            var btnCloseQr = new Tile
            {
                Kind = Style.Primary,
                Text = LocalizationService.Get(StringKeys.DialogClose),
                AutoSize = true,
                MinimumSize = new Size(LogicalToDeviceUnits(130), LogicalToDeviceUnits(38)),
                Anchor = AnchorStyles.None,
                DialogResult = DialogResult.OK,
                UseVisualStyleBackColor = true
            };

            layout.Controls.Add(picLargeQr, 0, 0);
            layout.Controls.Add(lblLargeUrl, 0, 1);
            layout.Controls.Add(lblSubInfo, 0, 2);
            layout.Controls.Add(btnCloseQr, 0, 3);
            qrForm.Controls.Add(layout);
            qrForm.AcceptButton = btnCloseQr;
            qrForm.CancelButton = btnCloseQr;
            LocalizationService.ApplyFormDirection(qrForm, picLargeQr, lblLargeUrl);

            qrForm.Load += (_, _) =>
            {
                WorkspaceStyle.Dialog(qrForm, Theme);
                lblSubInfo.ForeColor = cbPrivate.Checked ? Theme.Action : Theme.Quiet;
            };
            qrForm.ShowDialog(this);
        }

        // ═════════════════════════════════════════════════════════════════
        // Audio Diagnostics & Firewall Helper (Tab 2)
        // ═════════════════════════════════════════════════════════════════

        private void UpdateDiagnosticInfo()
        {
            lblAudioDiagInfo.Text = LocalizationService.Get(comboTestMic.SelectedIndex < 0
                ? StringKeys.TestMissing : _webServer.IsRunning && cbAudio.Checked
                ? StringKeys.TestLive : StringKeys.TestInput);
        }

        private void btnTestSpeaker_Click(object? sender, EventArgs e)
        {
            try
            {
                System.Media.SystemSounds.Asterisk.Play();
                Log("Played speaker test chime.");
            }
            catch (Exception ex)
            {
                Log($"Speaker test error: {ex.Message}");
            }
        }

        private async void btnTestMic_Click(object? sender, EventArgs e)
        {
            if (!btnTestMic.Enabled || comboTestMic.SelectedItem is not AudioDeviceDescriptor input) return;
            btnTestMic.Enabled = comboTestMic.Enabled = false;
            _testLevel.Visible = true;
            try
            {
                UpdateDiagnosticInfo();
                await RunMicTest(input, seconds =>
                {
                    if (!IsDisposed) btnTestMic.Text = seconds > 0
                        ? LocalizationService.Format(StringKeys.BtnTestMicSpeak, seconds)
                        : LocalizationService.Get(StringKeys.BtnTestMicPlaying);
                }, level =>
                {
                    if (!IsDisposed) _testLevel.Value = Math.Clamp((int)(level * 100), 0, 100);
                }, _testLifetime.Token);
                if (!IsDisposed) UpdateDiagnosticInfo();
            }
            catch (OperationCanceledException) when (_isShuttingDown || IsDisposed) { }
            catch (Exception ex)
            {
                if (!IsDisposed)
                {
                    lblAudioDiagInfo.Text = LocalizationService.Get(StringKeys.TestFailed);
                    Log($"Mic test error: {ex.Message}");
                }
            }
            finally
            {
                if (!IsDisposed)
                {
                    _testLevel.Visible = false;
                    _testLevel.Value = 0;
                    btnTestMic.Text = LocalizationService.Get(StringKeys.BtnTestMic);
                    comboTestMic.Enabled = true;
                    btnTestMic.Enabled = comboTestMic.SelectedIndex >= 0;
                    if (!btnTestMic.Enabled) UpdateDiagnosticInfo();
                }
            }
        }

        private async void btnFirewallRule_Click(object? sender, EventArgs e)
        {
            int port = (int)numPort.Value;
            btnFirewallRule.Enabled = false;
            try
            {
                bool exists = await FirewallHelper.RuleExistsAsync(port);
                if (exists)
                {
                    Log($"Windows Firewall rule for port {port} is already configured.");
                    if (!SuppressModalDialogsForTesting)
                    {
                        ShowWorkspacePrompt(this,
                            LocalizationService.Format(StringKeys.DialogFirewallActiveMsg, port),
                            LocalizationService.Get(StringKeys.DialogFirewallActiveTitle),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                    }
                    return;
                }

                bool added = await FirewallHelper.TryAddRuleAsync(port);
                if (added)
                {
                    Log($"Added Windows Firewall inbound rule for TCP port {port}.");
                    if (!SuppressModalDialogsForTesting)
                    {
                        ShowWorkspacePrompt(this,
                            LocalizationService.Format(StringKeys.DialogFirewallAddedMsg, port),
                            LocalizationService.Get(StringKeys.DialogFirewallAddedTitle),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                    }
                }
                else
                {
                    Log($"Firewall rule addition for port {port} was canceled or failed.");
                }
            }
            catch (Exception ex)
            {
                Log($"Firewall helper error: {ex.Message}");
            }
            finally
            {
                btnFirewallRule.Enabled = true;
            }
        }

        // ═════════════════════════════════════════════════════════════════
        // Capture & Network Device Population
        // ═════════════════════════════════════════════════════════════════

        private void PopulateNetworkAdapters()
        {
            if (_webServer.IsRunning) return;
            var previousIp = comboIPs.SelectedIndex >= 0 && comboIPs.SelectedIndex < _adapters.Count
                ? _adapters[comboIPs.SelectedIndex].IpAddress
                : null;

            comboIPs.Items.Clear();
            _adapters = NetworkHelper.GetAvailableAdapters();

            int selectedIndex = -1;
            for (int i = 0; i < _adapters.Count; i++)
            {
                comboIPs.Items.Add(_adapters[i].DisplayName);
                if (previousIp != null && _adapters[i].IpAddress == previousIp)
                {
                    selectedIndex = i;
                }
                else if (selectedIndex == -1 && _adapters[i].IsRecommended)
                {
                    selectedIndex = i;
                }
            }

            if (comboIPs.Items.Count > 0)
            {
                comboIPs.SelectedIndex = selectedIndex >= 0 ? selectedIndex : 0;
                SyncPairingInfo();
            }
        }

        private void btnRefreshIPs_Click(object? sender, EventArgs e)
        {
            PopulateNetworkAdapters();
            Log("Refreshed network adapters.");
        }

        private void PopulateCaptureSources()
        {
            var previousSelection = _captureSources.Count > 0 ? _captureEngine.CurrentSource.Id : null;

            comboScreens.Items.Clear();
            _captureSources.Clear();

            var screens = Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                var src = new ScreenCaptureSource(i);
                _captureSources.Add(src);
                comboScreens.Items.Add(src.DisplayName);
            }

            try
            {
                var windows = WindowEnumerator.GetShareableWindows();
                foreach (var win in windows)
                {
                    var src = new WindowCaptureSource(win.Handle, win.Title, win.ProcessName, win.Icon);
                    _captureSources.Add(src);
                    comboScreens.Items.Add(LocalizationService.Format(StringKeys.SourcePrefixWindow, win.Title));
                }
            }
            catch { }

            int newIndex = previousSelection == null ? 0 : _captureSources.FindIndex(s => s.Id == previousSelection);
            // Leave a missing window unselected. Never fall back to sharing the entire screen.
            if (newIndex < 0)
            {
                monitorPreview.SourceTitle = LocalizationService.Get(StringKeys.SourcePickerSelectedNone);
                monitorPreview.ResolutionText = "";
                monitorPreview.ClearPreview();
                RefreshWorkspace();
            }

            if (comboScreens.Items.Count > 0)
            {
                comboScreens.SelectedIndex = newIndex;
            }
        }

        private void comboScreens_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (comboScreens.SelectedIndex >= 0 && comboScreens.SelectedIndex < _captureSources.Count)
            {
                var source = _captureSources[comboScreens.SelectedIndex];
                _captureEngine.SetSource(source);
                SyncPreviewTimer();
                monitorPreview.SourceTitle = source.DisplayName;
                monitorPreview.ResolutionText = $"{source.Bounds.Width} × {source.Bounds.Height}";
                RefreshWorkspace();

                if (!_captureEngine.IsRunning)
                {
                    monitorPreview.ClearPreview();
                    _ = RefreshLocalPreviewAsync();
                }

                Log($"Capture source switched to: {source.DisplayName}");
                SaveSettings();
            }
        }

        private void btnRefreshScreens_Click(object? sender, EventArgs e)
        {
            PopulateCaptureSources();
            Log("Refreshed capture sources.");
        }

        private static string DeviceKey(AudioDeviceDescriptor device) =>
            device.Id ?? (device.IsInput ? "default-input" : "default-output");

        private void PopulateAudioDevices()
        {
            var previousInput = comboTestMic.SelectedItem as AudioDeviceDescriptor;
            var previous = _captureEngine.SelectedAudioDevice;

            comboAudioDevices.Items.Clear();
            _audioDevices = WasapiAudioCaptureService.GetAudioDevices();

            comboTestMic.Items.Clear();
            foreach (var input in _audioDevices.Where(d => d.IsInput && d.Device != null))
                comboTestMic.Items.Add(input with { Name = input.Device!.FriendlyName });
            if (comboTestMic.Items.Count > 0)
                comboTestMic.SelectedIndex = Math.Max(0, comboTestMic.Items.Cast<AudioDeviceDescriptor>().ToList()
                    .FindIndex(input => input.Id == previousInput?.Id));
            btnTestMic.Enabled = comboTestMic.Enabled && comboTestMic.SelectedIndex >= 0;
            comboTestMic.DropDownWidth = Math.Max(comboTestMic.Width, comboTestMic.Items.Cast<AudioDeviceDescriptor>()
                .Select(d => TextRenderer.MeasureText(d.Name, comboTestMic.Font).Width + SystemInformation.VerticalScrollBarWidth)
                .DefaultIfEmpty(0).Max());

            int selectedIndex = -1;
            for (int i = 0; i < _audioDevices.Count; i++)
            {
                comboAudioDevices.Items.Add(_audioDevices[i].Name.Replace("🎤 ", "").Replace("🔊 ", ""));
                if (previous != null && _audioDevices[i].IsInput == previous.IsInput && _audioDevices[i].Id == previous.Id)
                {
                    selectedIndex = i;
                }
            }

            if (previous != null && (selectedIndex < 0 || _audioDevices[selectedIndex].Device == null))
                cbAudio.Checked = false;
            if (comboAudioDevices.Items.Count > 0)
                comboAudioDevices.SelectedIndex = Math.Max(0, selectedIndex);
            UpdateDiagnosticInfo();
        }

        private void btnRefreshAudio_Click(object? sender, EventArgs e)
        {
            PopulateAudioDevices();
            UpdateDiagnosticInfo();
            Log("Refreshed audio devices.");
        }

        private void comboAudioDevices_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (comboAudioDevices.SelectedIndex >= 0 && comboAudioDevices.SelectedIndex < _audioDevices.Count)
            {
                var device = _audioDevices[comboAudioDevices.SelectedIndex];
                var previous = _captureEngine.SelectedAudioDevice;
                if (previous == null || DeviceKey(device) != DeviceKey(previous) || previous.Device?.ID != device.Device?.ID)
                    _captureEngine.SetAudioDevice(device);
                UpdateDiagnosticInfo();
                Log($"Audio capture device switched to: {device.Name}");
                SaveSettings();
            }
        }

        // ═════════════════════════════════════════════════════════════════
        // Server & Broadcast Lifecycle
        // ═════════════════════════════════════════════════════════════════

        private async void btnStartServer_Click(object? sender, EventArgs e)
        {
            if (!btnStartServer.Enabled || _isShuttingDown) return;
            if (_webServer.IsRunning)
            {
                await StopServerAsync();
            }
            else
            {
                await StartServerAsync();
            }
        }

        private async Task StartServerAsync()
        {
            try
            {
                if (SelectedSource == null || !SelectedSource.IsValid)
                {
                    if (!SuppressModalDialogsForTesting) ShowVisualSourcePicker();
                    return;
                }
                if (comboIPs.SelectedIndex < 0 || comboIPs.SelectedIndex >= _adapters.Count)
                {
                    if (!SuppressModalDialogsForTesting)
                    {
                        ShowWorkspacePrompt(
                            this,
                            LocalizationService.Get(StringKeys.DialogInvalidAdapter),
                            LocalizationService.Get(StringKeys.DialogErrorTitle),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }
                    return;
                }

                var adapter = _adapters[comboIPs.SelectedIndex];
                string displayHostIp = NetworkHelper.ResolveDisplayHostIp(adapter.IpAddress, _adapters);
                int port = (int)numPort.Value;
                bool requirePin = cbPrivate.Checked;
                string pin = txtPassword.Text.Trim();

                if (requirePin && string.IsNullOrEmpty(pin))
                {
                    if (!SuppressModalDialogsForTesting)
                    {
                        ShowWorkspacePrompt(
                            this,
                            LocalizationService.Get(StringKeys.DialogPinRequiredMsg),
                            LocalizationService.Get(StringKeys.DialogPinRequiredTitle),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                    }
                    return;
                }

                btnStartServer.Enabled = false;
                btnStartServer.Text = LocalizationService.Get(StringKeys.BtnStarting);

                _webServer.UpdateSecurity(requirePin, pin);
                await _webServer.StartAsync(adapter.IpAddress, port, displayHostIp);
                if (IsDisposed || Disposing || _isShuttingDown)
                {
                    await _webServer.StopAsync();
                    return;
                }

                int targetFps = comboFps.SelectedIndex switch
                {
                    0 => 15,
                    1 => 30,
                    2 => 60,
                    _ => 30
                };
                _captureEngine.TargetFps = targetFps;
                _captureEngine.Start();

                UpdateDiagnosticInfo();

                _broadcaster.SetQuality(qualitySlider.Value);

                btnStartServer.Text = LocalizationService.Get(StringKeys.BtnStopBroadcast);
                btnStartServer.Enabled = true;

                comboIPs.Enabled = false;
                numPort.Enabled = false;
                btnFreeze.Enabled = true;

                monitorPreview.IsLive = true;
                monitorPreview.FpsText = $"{targetFps}.0 FPS";
                monitorPreview.AudioInfoText = cbAudio.Checked
                    ? LocalizationService.Get(StringKeys.PreviewAudioActive)
                    : LocalizationService.Get(StringKeys.PreviewAudioMuted);

                _uptimeStopwatch.Restart();
                GoHome();
                _statsTimer.Start();
                RefreshWorkspace();

                SyncPairingInfo();
                SyncFleetMetrics();

                statusLabelServer.Text = LocalizationService.Format(StringKeys.StatusLiveFormat, txtURL.Text);
                statusLabelAudio.Text = cbAudio.Checked
                    ? LocalizationService.Get(StringKeys.StatusAudioOn)
                    : LocalizationService.Get(StringKeys.StatusAudioOff);

                string startLog = adapter.IsAllAdapters
                    ? $"Broadcast started on all adapters (0.0.0.0:{port}), viewer URL {txtURL.Text}"
                    : $"Broadcast started on {txtURL.Text}";
                Log(startLog);
                appNotify.ShowBalloonTip(
                    1000,
                    Constants.AppDisplayName,
                    LocalizationService.Format(StringKeys.TrayBalloonLive, txtURL.Text),
                    ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                await StopServerAsync(false);
                if (!SuppressModalDialogsForTesting)
                {
                    ShowWorkspacePrompt(
                        this,
                        LocalizationService.Format(StringKeys.DialogServerStartFailed, ex.Message),
                        LocalizationService.Get(StringKeys.DialogErrorTitle),
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
                Log($"Error starting server: {ex.Message}");
            }
        }

        private async Task StopServerAsync(bool notify = true)
        {
            try
            {
                btnStartServer.Enabled = false;
                if (notify) btnStartServer.Text = LocalizationService.Get(StringKeys.BtnStopping);

                SyncPairingInfo();
                _statsTimer.Stop();
                _uptimeStopwatch.Stop();

                await _webServer.StopAsync();
                await _captureEngine.StopAsync();
                _captureEngine.IsFrozen = false;

                btnStartServer.Text = LocalizationService.Get(StringKeys.BtnStartBroadcast);
                btnStartServer.Enabled = true;

                comboIPs.Enabled = true;
                numPort.Enabled = true;
                btnFreeze.Enabled = false;
                btnFreeze.Text = LocalizationService.Get(StringKeys.BtnFreezeScreen);

                SyncPairingInfo();
                UpdateDiagnosticInfo();
                monitorPreview.FpsText = "0.0 FPS";
                monitorPreview.AudioInfoText = cbAudio.Checked
                    ? LocalizationService.Get(StringKeys.PreviewAudioActive)
                    : LocalizationService.Get(StringKeys.PreviewAudioMuted);

                SyncFleetMetrics();
                RefreshViewerList();

                statusLabelServer.Text = LocalizationService.Get(StringKeys.StatusReady);
                statusLabelViewers.Text = LocalizationService.Format(StringKeys.StatusViewersPlural, 0);
                statusLabelFps.Text = "0 FPS";
                statusLabelData.Text = "0.0 MB";
                statusLabelUptime.Text = "00:00:00";
                statusLabelAudio.Text = cbAudio.Checked
                    ? LocalizationService.Get(StringKeys.StatusAudioOn)
                    : LocalizationService.Get(StringKeys.StatusAudioOff);

                if (!notify) return;
                Log("Broadcast stopped.");
                appNotify.ShowBalloonTip(
                    1000,
                    Constants.AppDisplayName,
                    LocalizationService.Get(StringKeys.TrayBalloonStopped),
                    ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                Log($"Error stopping server: {ex.Message}");
            }
            finally
            {
                if (!IsDisposed && !btnStartServer.Enabled)
                {
                    btnStartServer.Enabled = true;
                    btnStartServer.Text = LocalizationService.Get(_webServer.IsRunning ? StringKeys.BtnStopBroadcast : StringKeys.BtnStartBroadcast);
                    SyncPairingInfo();
                }
            }
        }

        private void OnStatsTimerTick(object? sender, EventArgs e)
        {
            int viewers = _broadcaster.ConnectedClientsCount;
            int fps = _broadcaster.CurrentFps;
            long bytes = _broadcaster.TotalBytesTransferred;
            string mbTransferred = (bytes / (1024.0 * 1024.0)).ToString("0.0");
            string uptime = _uptimeStopwatch.Elapsed.ToString(@"hh\:mm\:ss");

            monitorPreview.FpsText = $"{fps}.0 FPS";
            statusLabelFps.Text = $"{fps} FPS";
            statusLabelData.Text = $"{mbTransferred} MB";
            statusLabelUptime.Text = uptime;
            statusLabelViewers.Text = LocalizationService.Format(
                viewers == 1 ? StringKeys.StatusViewersSingular : StringKeys.StatusViewersPlural,
                viewers);
            statusLabelAudio.Text = _captureEngine.AudioEnabled
                ? LocalizationService.Get(StringKeys.StatusAudioOn)
                : LocalizationService.Get(StringKeys.StatusAudioOff);

            RefreshWorkspace();
            SyncFleetMetrics();
            if (tabControlMain.SelectedIndex == 1)
            {
                RefreshViewerList();
            }
        }

        // ═════════════════════════════════════════════════════════════════
        // UI Control Handlers
        // ═════════════════════════════════════════════════════════════════

        private void btnCopyUrl_Click(object? sender, EventArgs e)
        {
            if (InvitationAvailable)
            {
                try
                {
                    Clipboard.SetText(txtURL.Text);
                    btnCopyUrl.Text = LocalizationService.Get(StringKeys.BtnCopied);
                    var timer = new System.Windows.Forms.Timer { Interval = 1200 };
                    timer.Tick += (s, args) =>
                    {
                        if (!IsDisposed) btnCopyUrl.Text = LocalizationService.Get(StringKeys.BtnCopy);
                        timer.Stop();
                        timer.Dispose();
                    };
                    timer.Start();
                    Log("Stream URL copied to clipboard.");
                }
                catch { }
            }
        }

        private void btnLaunch_Click(object? sender, EventArgs e)
        {
            if (InvitationAvailable)
            {
                try
                {
                    Process.Start(new ProcessStartInfo(txtURL.Text) { UseShellExecute = true });
                    Log("Opened stream URL in default web browser.");
                }
                catch (Exception ex)
                {
                    Log($"Failed to open browser: {ex.Message}");
                }
            }
        }

        private void btnFreeze_Click(object? sender, EventArgs e)
        {
            _captureEngine.IsFrozen = !_captureEngine.IsFrozen;
            RefreshWorkspace();
            btnFreeze.Text = _captureEngine.IsFrozen
                ? LocalizationService.Get(StringKeys.BtnResumeScreen)
                : LocalizationService.Get(StringKeys.BtnFreezeScreen);
            Log(_captureEngine.IsFrozen ? "Stream frame frozen." : "Stream frame resumed.");
        }

        private void cbCaptureMouse_CheckedChanged(object? sender, EventArgs e)
        {
            _captureEngine.CaptureMouse = cbCaptureMouse.Checked;
            menuCaptureShowMouse.Checked = cbCaptureMouse.Checked;
            SaveSettings();
        }

        private void cbAudio_CheckedChanged(object? sender, EventArgs e)
        {
            bool enabled = cbAudio.Checked;
            _captureEngine.SetAudioEnabled(enabled);
            menuCaptureEnableAudio.Checked = enabled;
            btnQuickMute.Text = enabled
                ? LocalizationService.Get(StringKeys.BtnMuteAudio)
                : LocalizationService.Get(StringKeys.BtnUnmuteAudio);
            statusLabelAudio.Text = enabled
                ? LocalizationService.Get(StringKeys.StatusAudioOn)
                : LocalizationService.Get(StringKeys.StatusAudioOff);
            lblAudioMeterText.Text = enabled
                ? LocalizationService.Get(StringKeys.LblVolumeSilent)
                : LocalizationService.Get(StringKeys.LblVolumeMuted);
            monitorPreview.AudioInfoText = enabled
                ? LocalizationService.Get(StringKeys.PreviewAudioActive)
                : LocalizationService.Get(StringKeys.PreviewAudioMuted);

            comboAudioDevices.Enabled = true;
            btnRefreshAudio.Enabled = true;
            pbAudioMeter.Enabled = enabled;

            if (!enabled) pbAudioMeter.Value = 0;

            UpdateDiagnosticInfo();
            SaveSettings();
        }

        public void GenerateNewPin()
        {
            txtPassword.Text = System.Security.Cryptography.RandomNumberGenerator.GetInt32(1000, 10000).ToString();
            Log("Generated a new session PIN.");
        }

        private void cbPrivate_CheckedChanged(object? sender, EventArgs e)
        {
            txtPassword.Enabled = cbPrivate.Checked;
            btnGenPin.Enabled = cbPrivate.Checked;
            btnCopyPin.Enabled = cbPrivate.Checked && !string.IsNullOrWhiteSpace(txtPassword.Text);
            menuNetworkPinProtection.Checked = cbPrivate.Checked;
            menuNetworkGenPin.Enabled = cbPrivate.Checked;
            menuNetworkCopyPin.Enabled = btnCopyPin.Enabled;

            if (cbPrivate.Checked && string.IsNullOrWhiteSpace(txtPassword.Text))
            {
                GenerateNewPin();
            }

            if (_webServer.IsRunning)
            {
                _webServer.UpdateSecurity(cbPrivate.Checked, txtPassword.Text.Trim());
            }

            SyncPairingInfo();
            SaveSettings();
        }

        private void RestoreActivePin()
        {
            if (_webServer.IsRunning && cbPrivate.Checked && string.IsNullOrWhiteSpace(txtPassword.Text))
                txtPassword.Text = _webServer.PinCode;
        }

        private void txtPassword_TextChanged(object? sender, EventArgs e)
        {
            btnCopyPin.Enabled = cbPrivate.Checked && !string.IsNullOrWhiteSpace(txtPassword.Text);
            menuNetworkCopyPin.Enabled = btnCopyPin.Enabled;

            if (_webServer.IsRunning && cbPrivate.Checked && !string.IsNullOrWhiteSpace(txtPassword.Text))
            {
                _webServer.UpdateSecurity(true, txtPassword.Text.Trim());
            }

            SyncPairingInfo();
            SaveSettings();
        }

        private void btnGenPin_Click(object? sender, EventArgs e)
        {
            GenerateNewPin();
        }

        private void btnCopyPin_Click(object? sender, EventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(txtPassword.Text))
            {
                try
                {
                    Clipboard.SetText(txtPassword.Text.Trim());
                    btnCopyPin.Text = LocalizationService.Get(StringKeys.BtnCopied);
                    var timer = new System.Windows.Forms.Timer { Interval = 1200 };
                    timer.Tick += (s, args) =>
                    {
                        if (!IsDisposed) btnCopyPin.Text = LocalizationService.Get(StringKeys.BtnCopy);
                        timer.Stop();
                        timer.Dispose();
                    };
                    timer.Start();
                    Log("Session PIN copied to clipboard.");
                }
                catch { }
            }
        }

        private void qualitySlider_Scroll(object? sender, EventArgs e)
        {
            UpdateQualityLabel();
            _broadcaster.SetQuality(qualitySlider.Value);
            SaveSettings();
        }

        private void UpdateQualityLabel()
        {
            lblQuality.Text = $"{qualitySlider.Value}%";
        }

        private void comboFps_SelectedIndexChanged(object? sender, EventArgs e)
        {
            int targetFps = comboFps.SelectedIndex switch
            {
                0 => 15,
                1 => 30,
                2 => 60,
                _ => 30
            };
            _captureEngine.TargetFps = targetFps;
            SaveSettings();
        }

        private void comboLanguage_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (_isLoadingSettings || comboLanguage.SelectedIndex < 0 || comboLanguage.SelectedIndex >= _languageOptions.Count)
            {
                return;
            }

            string selectedCode = _languageOptions[comboLanguage.SelectedIndex].Code;
            SaveSettings();

            string resolvedTarget = LocalizationService.ResolveSupportedCultureName(selectedCode);
            bool requiresRestart = !resolvedTarget.Equals(_startupLanguageCode, StringComparison.OrdinalIgnoreCase);
            lblLanguageRestartHint.Visible = requiresRestart;

            if (!requiresRestart)
            {
                return;
            }

            Log($"Language preference saved ({selectedCode}). Restart ScreenTask to apply.");

            if (SuppressModalDialogsForTesting)
            {
                return;
            }

            bool isBroadcastActive = (_webServer != null && _webServer.IsRunning) ||
                                     (_captureEngine != null && _captureEngine.IsRunning);

            if (isBroadcastActive)
            {
                ShowWorkspacePrompt(
                    this,
                    LocalizationService.Get(StringKeys.DialogLanguageRestartLiveMsg),
                    LocalizationService.Get(StringKeys.DialogLanguageRestartTitle),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            var restartChoice = ShowWorkspacePrompt(
                this,
                LocalizationService.Get(StringKeys.DialogLanguageRestartIdleMsg),
                LocalizationService.Get(StringKeys.DialogLanguageRestartTitle),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (restartChoice == DialogResult.Yes)
            {
                _ = RestartApplicationAsync();
            }
        }

        private async Task RestartApplicationAsync()
        {
            if (_isShuttingDown)
            {
                return;
            }

            _isShuttingDown = true;
            _isExitingExplicitly = true;

            try
            {
                Hide();
                appNotify.Visible = false;
            }
            catch (Exception)
            {
                // Ignore UI hide errors during restart
            }

            await PerformGracefulShutdownAsync();
            _isGracefulShutdownComplete = true;

            Application.Restart();
            Close();
        }

        private void btnCopyLog_Click(object? sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(txtLog.Text))
            {
                try
                {
                    Clipboard.SetText(txtLog.Text);
                    btnCopyLog.Text = LocalizationService.Get(StringKeys.BtnCopied);
                    var timer = new System.Windows.Forms.Timer { Interval = 1200 };
                    timer.Tick += (s, args) =>
                    {
                        if (!IsDisposed) btnCopyLog.Text = LocalizationService.Get(StringKeys.BtnCopyLog);
                        timer.Stop();
                        timer.Dispose();
                    };
                    timer.Start();
                }
                catch { }
            }
        }

        public void Log(string message)
        {
            if (IsDisposed || txtLog.IsDisposed) return;
            try
            {
                string entry = $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}";
                if (InvokeRequired)
                {
                    if (IsHandleCreated)
                    {
                        BeginInvoke(() =>
                        {
                            if (!txtLog.IsDisposed) txtLog.AppendText(entry);
                        });
                    }
                }
                else
                {
                    txtLog.AppendText(entry);
                }
            }
            catch { }
        }

        internal FeedbackDiagnosticsSnapshot BuildFeedbackDiagnosticsSnapshot()
        {
            string sourceType = "Screen";
            if (comboScreens.SelectedIndex >= 0 && comboScreens.SelectedIndex < _captureSources.Count)
            {
                sourceType = _captureSources[comboScreens.SelectedIndex] is WindowCaptureSource
                    ? "Application Window"
                    : "Display Monitor";
            }

            string audioType = "None";
            if (comboAudioDevices.SelectedIndex >= 0 && comboAudioDevices.SelectedIndex < _audioDevices.Count)
            {
                audioType = _audioDevices[comboAudioDevices.SelectedIndex].IsInput
                    ? "Microphone Input"
                    : "System Output Loopback";
            }

            int fps = comboFps.SelectedIndex switch
            {
                0 => 15,
                1 => 30,
                2 => 60,
                _ => 30
            };

            string[] allLines = txtLog.Text.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
            string recentLogs = string.Join(Environment.NewLine, allLines.TakeLast(20));

            return new FeedbackDiagnosticsSnapshot
            {
                AppVersion = Constants.AppVersion,
                CaptureSourceType = sourceType,
                TargetFps = fps,
                ImageQuality = qualitySlider.Value,
                IsAudioEnabled = cbAudio.Checked,
                AudioDeviceType = audioType,
                IsServerRunning = _webServer.IsRunning,
                IsPinProtected = cbPrivate.Checked,
                ActiveViewers = _broadcaster.ConnectedClientsCount,
                RecentLogLines = recentLogs
            };
        }

        internal void ShowFeedbackDialog(FeedbackType initialType = FeedbackType.BugReport)
        {
            using var dialog = new FeedbackForm(BuildFeedbackDiagnosticsSnapshot(), initialType);
            dialog.ShowDialog(this);
        }

        private DialogResult ShowWorkspacePrompt(IWin32Window? owner, string message, string title,
            MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
        {
            using var prompt = new WorkspacePrompt(message, title, buttons, icon, defaultButton, Theme);
            if (owner == null)
            {
                prompt.StartPosition = FormStartPosition.CenterScreen;
                prompt.ShowInTaskbar = true;
            }
            return prompt.ShowDialog(owner);
        }

        // ═════════════════════════════════════════════════════════════════
        // Settings Persistence
        // ═════════════════════════════════════════════════════════════════

        public string GetSettingsFilePath()
        {
            if (!string.IsNullOrEmpty(CustomSettingsFilePath))
            {
                return CustomSettingsFilePath;
            }

            bool isUnitTest = AppDomain.CurrentDomain.GetAssemblies()
                .Any(a => a.GetName().Name?.StartsWith("xunit", StringComparison.OrdinalIgnoreCase) == true);
            if (isUnitTest)
            {
                return Path.Combine(Path.GetTempPath(), $"screentask_test_inst_{_instanceId}.xml");
            }

            string appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScreenTask");
            string appDataPath = Path.Combine(appDataDir, "settings.xml");
            if (File.Exists(appDataPath))
            {
                return appDataPath;
            }

            string portablePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Constants.AppSettingsFileName);
            string portableMarker = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "portable.txt");
            if (File.Exists(portableMarker) || File.Exists(portablePath))
            {
                return portablePath;
            }

            string cwdPath = Path.GetFullPath(Constants.AppSettingsFileName);
            if (File.Exists(cwdPath))
            {
                try
                {
                    Directory.CreateDirectory(appDataDir);
                    File.Copy(cwdPath, appDataPath, overwrite: true);
                    return appDataPath;
                }
                catch
                {
                    return cwdPath;
                }
            }

            try
            {
                Directory.CreateDirectory(appDataDir);
                return appDataPath;
            }
            catch
            {
                return portablePath;
            }
        }

        public void LoadSettings()
        {
            bool previousLoadingState = _isLoadingSettings;
            _isLoadingSettings = true;
            try
            {
                string filePath = GetSettingsFilePath();
                if (File.Exists(filePath))
                {
                    var serializer = new XmlSerializer(typeof(AppSettings));
                    using var file = File.OpenRead(filePath);
                    _currentSettings = (AppSettings)serializer.Deserialize(file)!;
                    _currentSettings.MigrateLegacySettings();

                    cbPrivate.Checked = _currentSettings.IsPrivateSession;
                    cbCaptureMouse.Checked = _currentSettings.IsShowMouseEnabled;
                    // Presenter must explicitly opt-in to audio streaming each session
                    _currentSettings.IsAudioEnabled = false;
                    cbAudio.Checked = false;
                    comboAudioDevices.Enabled = true;
                    btnRefreshAudio.Enabled = true;
                    pbAudioMeter.Enabled = false;
                    cbAutoStart.Checked = _currentSettings.IsAutoStartServerEnabled;
                    cbMiniStart.Checked = _currentSettings.IsStartMinimizedEnabled;
                    cbCloseToTray.Checked = _currentSettings.IsCloseToTrayEnabled;
                    txtPassword.Text = _currentSettings.PinCode;
                    txtPassword.Enabled = cbPrivate.Checked;
                    numPort.Value = Math.Clamp(_currentSettings.Port, 1, 65535);
                    qualitySlider.Value = Math.Clamp(_currentSettings.ImageQuality, 20, 100);
                    UpdateQualityLabel();

                    int fpsIdx = _currentSettings.TargetFps switch
                    {
                        15 => 0,
                        30 => 1,
                        60 => 2,
                        _ => 1
                    };
                    comboFps.SelectedIndex = fpsIdx;

                    if (!string.IsNullOrEmpty(_currentSettings.IP))
                    {
                        var match = _adapters.FirstOrDefault(a => a.IpAddress == _currentSettings.IP);
                        if (match != null)
                        {
                            comboIPs.SelectedIndex = _adapters.IndexOf(match);
                        }
                    }

                    if (_currentSettings.SelectedScreenIndex >= 0 && _currentSettings.SelectedScreenIndex < comboScreens.Items.Count)
                    {
                        comboScreens.SelectedIndex = _currentSettings.SelectedScreenIndex;
                    }

                    if (!string.IsNullOrEmpty(_currentSettings.SelectedAudioDeviceId))
                    {
                        int devIdx = _audioDevices.FindIndex(d => DeviceKey(d) == _currentSettings.SelectedAudioDeviceId);
                        if (devIdx >= 0 && devIdx < comboAudioDevices.Items.Count)
                        {
                            comboAudioDevices.SelectedIndex = devIdx;
                        }
                    }

                    int langIdx = _languageOptions.FindIndex(o =>
                        o.Code.Equals(_currentSettings.Language, StringComparison.OrdinalIgnoreCase));
                    comboLanguage.SelectedIndex = langIdx >= 0 ? langIdx : 0;
                    lblLanguageRestartHint.Visible = false;
                }
                else
                {
                    cbAudio.Checked = false;
                    comboAudioDevices.Enabled = true;
                    btnRefreshAudio.Enabled = true;
                    pbAudioMeter.Enabled = false;
                    comboFps.SelectedIndex = 1;
                    if (comboLanguage.Items.Count > 0)
                    {
                        comboLanguage.SelectedIndex = 0;
                    }
                    lblLanguageRestartHint.Visible = false;
                }
            }
            catch (Exception ex)
            {
                Log($"Could not load settings: {ex.Message}");
            }
            finally
            {
                _isLoadingSettings = previousLoadingState;
            }
        }

        public void SaveSettings()
        {
            if (_isLoadingSettings) return;

            try
            {
                _currentSettings.Port = (int)numPort.Value;
                _currentSettings.PinCode = txtPassword.Text;
                _currentSettings.IsShowMouseEnabled = cbCaptureMouse.Checked;
                _currentSettings.IsAudioEnabled = cbAudio.Checked;
                _currentSettings.IsPrivateSession = cbPrivate.Checked;
                _currentSettings.IsAutoStartServerEnabled = cbAutoStart.Checked;
                _currentSettings.IsStartMinimizedEnabled = cbMiniStart.Checked;
                _currentSettings.IsCloseToTrayEnabled = cbCloseToTray.Checked;
                _currentSettings.ImageQuality = qualitySlider.Value;
                _currentSettings.TargetFps = comboFps.SelectedIndex switch
                {
                    0 => 15,
                    1 => 30,
                    2 => 60,
                    _ => 30
                };

                if (comboIPs.SelectedIndex >= 0 && comboIPs.SelectedIndex < _adapters.Count)
                {
                    _currentSettings.IP = _adapters[comboIPs.SelectedIndex].IpAddress;
                }

                if (comboScreens.SelectedIndex >= 0 && comboScreens.SelectedIndex < _captureSources.Count)
                {
                    _currentSettings.SelectedScreenIndex = comboScreens.SelectedIndex;
                }

                if (comboAudioDevices.SelectedIndex >= 0 && comboAudioDevices.SelectedIndex < _audioDevices.Count)
                {
                    _currentSettings.SelectedAudioDeviceId = DeviceKey(_audioDevices[comboAudioDevices.SelectedIndex]);
                }

                if (comboLanguage.SelectedIndex >= 0 && comboLanguage.SelectedIndex < _languageOptions.Count)
                {
                    _currentSettings.Language = _languageOptions[comboLanguage.SelectedIndex].Code;
                }

                string filePath = GetSettingsFilePath();
                string? dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var serializer = new XmlSerializer(typeof(AppSettings));
                string tempFile = filePath + $".tmp_{Guid.NewGuid():N}";
                using (var file = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    serializer.Serialize(file, _currentSettings);
                }
                File.Move(tempFile, filePath, overwrite: true);
            }
            catch
            {
                try
                {
                    string filePath = GetSettingsFilePath();
                    var serializer = new XmlSerializer(typeof(AppSettings));
                    using var file = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
                    serializer.Serialize(file, _currentSettings);
                }
                catch (Exception ex)
                {
                    Log($"Could not save settings: {ex.Message}");
                }
            }
        }

        // ═════════════════════════════════════════════════════════════════
        // Tray, Updates & Graceful Shutdown
        // ═════════════════════════════════════════════════════════════════

        private void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            BringToFront();
            Focus();
        }

        private void appNotify_Click(object? sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized)
            {
                RestoreFromTray();
            }
        }

        private void statusLabelCopyright_Click(object? sender, EventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(Constants.WebsiteUrl) { UseShellExecute = true });
            }
            catch { }
        }

        private async Task CheckForUpdatesAsync(bool manualCheck = false)
        {
            try
            {
                if (_httpClient.DefaultRequestHeaders.UserAgent.Count == 0)
                {
                    _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(Constants.UserAgent);
                }

                var response = await _httpClient.GetStringAsync(Constants.GitHubApiLatestReleaseUrl);
                using var doc = JsonDocument.Parse(response);
                if (doc.RootElement.TryGetProperty("tag_name", out var tagElem))
                {
                    string latestTag = tagElem.GetString() ?? "";
                    string releaseUrl = Constants.GitHubReleasesUrl;
                    if (doc.RootElement.TryGetProperty("html_url", out var urlElem) &&
                        !string.IsNullOrWhiteSpace(urlElem.GetString()))
                    {
                        releaseUrl = urlElem.GetString()!;
                    }

                    if (!string.IsNullOrEmpty(latestTag) &&
                        TryParseNormalizedVersion(latestTag, out var latest) &&
                        TryParseNormalizedVersion(Constants.AppVersion, out var curr) &&
                        latest > curr)
                    {
                        if (!SuppressModalDialogsForTesting && IsHandleCreated && !IsDisposed)
                        {
                            BeginInvoke(() =>
                            {
                                if (ShowWorkspacePrompt(
                                    this,
                                    LocalizationService.Format(StringKeys.DialogUpdateMsg, latestTag),
                                    LocalizationService.Get(StringKeys.DialogUpdateTitle),
                                    MessageBoxButtons.YesNo,
                                    MessageBoxIcon.Information) == DialogResult.Yes)
                                {
                                    try { Process.Start(new ProcessStartInfo(releaseUrl) { UseShellExecute = true }); } catch { }
                                }
                            });
                        }
                    }
                    else if (manualCheck && IsHandleCreated && !IsDisposed)
                    {
                        BeginInvoke(() =>
                        {
                            ShowWorkspacePrompt(
                                this,
                                LocalizationService.Format(StringKeys.DialogUpToDateMsg, Constants.AppVersion),
                                LocalizationService.Get(StringKeys.DialogUpToDateTitle),
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information);
                        });
                    }
                }
            }
            catch
            {
                if (manualCheck && IsHandleCreated && !IsDisposed)
                {
                    BeginInvoke(() =>
                    {
                        ShowWorkspacePrompt(
                            this,
                            LocalizationService.Get(StringKeys.DialogUpdateCheckFail),
                            LocalizationService.Get(StringKeys.DialogUpdateCheckTitle),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                    });
                }
            }
        }

        internal static bool TryParseNormalizedVersion(string? versionText, out Version normalized)
        {
            normalized = new Version(0, 0, 0, 0);
            if (string.IsNullOrWhiteSpace(versionText))
            {
                return false;
            }

            string cleaned = versionText.Trim().TrimStart('v', 'V');
            int suffixIdx = cleaned.IndexOfAny(['-', '+']);
            if (suffixIdx > 0)
            {
                cleaned = cleaned[..suffixIdx];
            }

            if (!Version.TryParse(cleaned, out var parsed))
            {
                return false;
            }

            normalized = new Version(
                parsed.Major,
                parsed.Minor,
                parsed.Build < 0 ? 0 : parsed.Build,
                parsed.Revision < 0 ? 0 : parsed.Revision);
            return true;
        }

        private void frmMain_Resize(object? sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized && cbCloseToTray.Checked)
            {
                Hide();
            }
        }

        public async Task PerformGracefulShutdownAsync()
        {
            try
            {
                _localTimer.Stop();
                _testLifetime.Cancel();
                _statsTimer.Stop();
                _statsTimer.Dispose();
                _deviceChangeTimer.Stop();
                _deviceChangeTimer.Dispose();
            }
            catch { }

            if (_webServer != null && _webServer.IsRunning)
            {
                try
                {
                    var stopWebTask = Task.Run(async () => await _webServer.StopAsync());
                    await Task.WhenAny(stopWebTask, Task.Delay(2000));
                }
                catch { }
            }

            if (_captureEngine != null)
            {
                try
                {
                    var stopCaptureTask = Task.Run(async () =>
                    {
                        try { await _captureEngine.StopAsync(); } catch { }
                        try { _captureEngine.Dispose(); } catch { }
                    });
                    await Task.WhenAny(stopCaptureTask, Task.Delay(2000));
                }
                catch { }
            }

            // Dispose this last, so viewers receive the end message instead of a lost connection.
            try
            {
                _broadcaster?.Dispose();
            }
            catch { }

            try
            {
                SaveSettings();
            }
            catch { }

            try
            {
                appNotify?.Dispose();
            }
            catch { }
        }

        private async void frmMain_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (_isGracefulShutdownComplete)
            {
                return;
            }

            bool isBroadcastActive = (_webServer != null && _webServer.IsRunning) ||
                                     (_captureEngine != null && _captureEngine.IsRunning);

            if (!_isExitingExplicitly && cbCloseToTray.Checked && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                WindowState = FormWindowState.Minimized;
                Hide();
                string balloonMsg = isBroadcastActive
                    ? LocalizationService.Get(StringKeys.TrayBalloonMinimizedLive)
                    : LocalizationService.Get(StringKeys.TrayBalloonMinimizedIdle);
                appNotify.ShowBalloonTip(1000, Constants.AppDisplayName, balloonMsg, ToolTipIcon.Info);
                return;
            }

            if (_isShuttingDown)
            {
                e.Cancel = true;
                return;
            }

            if (isBroadcastActive && !SuppressModalDialogsForTesting && e.CloseReason == CloseReason.UserClosing)
            {
                IWin32Window? dialogOwner = Visible ? this : null;
                var dialogResult = ShowWorkspacePrompt(
                    dialogOwner,
                    LocalizationService.Get(StringKeys.DialogExitConfirmMsg),
                    LocalizationService.Get(StringKeys.DialogExitConfirmTitle),
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2);

                if (dialogResult != DialogResult.Yes)
                {
                    e.Cancel = true;
                    _isExitingExplicitly = false;
                    return;
                }
            }

            e.Cancel = true;
            _isShuttingDown = true;
            _isExitingExplicitly = true;

            try
            {
                Hide();
                appNotify.Visible = false;
            }
            catch { }

            await PerformGracefulShutdownAsync();

            _isGracefulShutdownComplete = true;

            try
            {
                Close();
            }
            catch
            {
                Application.Exit();
            }
        }
    }
}
