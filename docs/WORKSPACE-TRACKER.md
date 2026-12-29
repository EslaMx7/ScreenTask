# ScreenTask workspace tracker

Issue #109 • Desktop 01 and embedded viewer 02 • Approved interactive design, 29 December 2026.

A check means the implementation is in this branch. See verification below for test scope.
Use sample frames for captures. Never include private desktops, live PINs or real device identifiers in artifacts.

## Windows host

- [ ] Persistent header, footer, overflow menu, keyboard navigation, tray and close behavior
- [ ] Home with local preview, source details, pointer and audio summary, expand and change source
- [ ] Live, frozen and stopping states, elapsed time, copy link, invitation, access and loopback
- [ ] Share settings with screen, audio, network and access groups
- [ ] Viewers with empty state, per-session actions, latency and group messages
- [ ] Settings with General, Appearance, Video, Audio, Network, Access, Diagnostics and About
- [ ] Independent microphone selector, test feedback, speaker test and firewall request
- [ ] Source picker with screen and window tabs, selection, empty state and refresh
- [ ] Enlarged QR, exit, restart, update, errors, confirmation and information prompts
- [ ] Feedback and crash report with editable details and optional diagnostics

## Embedded browser

- [ ] Viewer header, appearance, language, project links and responsive toolbar
- [ ] First frame, live, freeze, disconnect, retry and host stop
- [ ] PIN, errors, announcements, audio, volume, speaker test and diagnostics
- [ ] Fit, zoom, full screen, snapshot and control visibility

## Verification

- [ ] Focus, RTL, localized text, theme contrast, compact windows and scaling
- [ ] Build, tests, local viewer checks, independent review and standalone package
