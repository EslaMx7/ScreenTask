# ScreenTask workspace tracker

Issue #109 • Desktop 01 and embedded viewer 02 • Approved interactive design, 29 December 2026. Released in version 3.0.

A check means the implementation is in this branch. See verification below for test scope.
Use sample frames for captures. Never include private desktops, live PINs or real device identifiers in artifacts.

## Windows host

- [x] Persistent header, footer, overflow menu, keyboard navigation, tray and close behavior
- [x] Home with local preview, source details, pointer and audio summary, expand and change source
- [x] Live, frozen and stopping states, elapsed time, copy link, invitation, access and loopback
- [x] Share settings with screen, audio, network and access groups
- [x] Viewers with empty state, per-session actions, latency and group messages
- [x] Settings with General, Appearance, Video, Audio, Network, Access, Diagnostics and About
- [x] One audio device list for sharing and tests, test feedback, speaker test and firewall request
- [x] Source picker with screen and window tabs, selection, empty state and refresh
- [x] Enlarged QR, exit, restart, update, errors, confirmation and information prompts
- [x] Feedback and crash report with editable details and optional diagnostics

## Embedded browser

- [x] Viewer header, appearance, language, project links and responsive toolbar
- [x] First frame, live, freeze, disconnect, retry and host stop
- [x] PIN, errors, announcements, audio, speaker test and diagnostics
- [x] Fit, zoom, full screen, snapshot and control visibility

## Defects found and fixed during verification

- [x] Dropdowns stayed white in the dark theme, because Windows visual styles ignore the field color
- [x] Device symbols in the viewer list showed as empty boxes
- [x] Disconnect waited without limit for a viewer that stopped responding
- [x] The viewer panel could show "Connecting" while the picture was live
- [x] The invitation heading showed "Live" while the picture was frozen
- [x] The diagnostics table kept an empty message card
- [x] Source names lost their bracket order in Arabic
- [x] Uneven card margins, a crowded firewall button and mixed "broadcast" wording

## Changes from the first test build

- [x] Logo: outline display like the original PNG, in the host header, the viewer header and the browser tab
- [x] Live: Open link button beside Copy link
- [x] Settings, Appearance: light and dark theme boxes with a color sample, one selected
- [x] Settings, Audio: one device list. The microphone test uses it and works with Share audio off
- [x] Update check: reads the documented release link first and the GitHub API as a backup
- [x] Release workflow: stops when the tag does not match the app version
- [x] Source picker: pointer option removed. Share settings keeps the only one
- [x] Header: website link beside the logo

## Changes from the second test build

- [x] Header: Ready or Live before the viewer count. Settings and the menu at the far edge
- [x] Viewer: automatic reconnect every 5 seconds after stop, removal or connection loss. On by default, saved per browser
- [x] Viewer: a removed viewer sees "Disconnected by the host"
- [x] Viewer: the menu opens above every status screen
- [x] Viewer: speaker symbol for muted audio, with Diagnostics beside it. No volume slider
- [x] Viewer: thin header. One Diagnostics dialog holds resolution, frame rate, latency, incoming audio and the speaker test
- [x] Version 3.0 keeps this behavior: a removed viewer can join again. A block list is a possible later feature

## Defects found in the independent review

- [x] The picture address answered without the PIN
- [x] Viewer status details showed before the PIN was accepted
- [x] Viewers did not always get "Sharing ended" when the app closed
- [x] Mute and disconnect did not reach the audio connection of that viewer
- [x] A slow viewer could lose the "Sharing ended" message during shutdown
- [x] Danger text was not readable in the light theme

## Verification

- [x] Compact window at 150% scaling, light and dark, English and Arabic. German at 100%.
- [x] Focus, minimum size, localized text and dropdown colors in the test suite
- [x] Loopback session with two viewers: live, mute, disconnect, freeze, resume and stop
- [x] Edge viewer: wrong PIN, correct PIN, first frame, freeze, resume and host stop
- [x] Independent review: 9 of 10 findings confirmed and fixed
- [x] Standalone package starts alone and holds all seven languages

## Needs a person or a device

- [ ] Hear the microphone and speaker tests on real hardware
- [ ] Open the QR code link on a phone over Wi-Fi
- [ ] Approve the firewall request in the Windows administrator prompt
