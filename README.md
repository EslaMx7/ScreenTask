# ScreenTask

**Your screen, on every screen in the room.**

ScreenTask shares your Windows screen and sound over Wi-Fi or a network cable. People nearby scan a QR code or open a link in any browser. No internet, no accounts, and nothing to install on their side.

[![Latest release](https://img.shields.io/github/v/release/EslaMx7/ScreenTask?style=flat-square&color=10b981)](https://github.com/EslaMx7/ScreenTask/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/EslaMx7/ScreenTask/total?style=flat-square&color=0ea5e9)](https://github.com/EslaMx7/ScreenTask/releases)
[![CI](https://img.shields.io/github/actions/workflow/status/EslaMx7/ScreenTask/ci.yml?branch=master&style=flat-square&label=CI)](https://github.com/EslaMx7/ScreenTask/actions/workflows/ci.yml)
[![License: GPLv3](https://img.shields.io/badge/license-GPLv3-blue.svg?style=flat-square)](LICENSE)

[![The ScreenTask window: live preview, QR code, Copy link and Open link buttons, viewer count, and Stop sharing](docs/images/v3-main.png)](https://screentask.eslamx.com/)

## Download

### [⬇ Download ScreenTask 3.0 for Windows](https://github.com/EslaMx7/ScreenTask/releases/download/v3.0/ScreenTask-v3.0-win-x64-standalone.exe)

Free. Windows 10 and 11, 64-bit. No install: download the file and double-click it. Viewers do not download anything.

> **Windows shows a blue "Windows protected your PC" box?** That is normal for free apps without a paid certificate. Click **More info**, then **Run anyway**.

Other downloads:

- **Small portable version** ([.zip, about 7 MB](https://github.com/EslaMx7/ScreenTask/releases/download/v3.0/ScreenTask-v3.0-win-x64-portable.zip)): for PCs that already have the Microsoft .NET 10 Desktop Runtime.
- **Windows Vista, 7, 8, or a 32-bit PC:** get the classic [ScreenTask v1.2](https://screentask.eslamx.com/v1).
- **Linux and macOS:** try the [community-made Java version](https://github.com/ahmadomar/ScreenTask).

## How it works

1. Select **Change source** to share a monitor or an app window.
2. Open **Share settings** to choose a network, port or audio device. Turn on the PIN for a private session.
3. Select **Start sharing**. Audio stays off until you enable it.
4. Ask viewers on the same network to scan the QR code or open the copied link.
5. Select the viewer count to mute a viewer, disconnect a device or send an announcement.

Use **Freeze** to pause the picture. Audio has a separate switch.
The gear opens Settings. Select Audio to test a microphone without sharing it. Select Diagnostics to view or copy the log.
Use the three dots or F10 for secondary commands. Press Escape to return home.

| Share settings | Viewers |
| :---: | :---: |
| ![Share settings with screen, audio, network and access groups](docs/images/v3-share-settings.png) | ![Viewers page with three devices and a message box](docs/images/v3-viewers.png) |

### In the browser

![The viewer in a desktop browser with a thin header and floating controls](docs/images/v3-viewer-desktop.png)

Move the pointer, tap the screen or press Tab to show the floating controls. Select the speaker to hear the sound.
Open **Diagnostics** for resolution, frame rate, latency and a speaker test. The viewer reconnects by itself every 5 seconds when the connection drops.

## What you get

- **Smooth video.** Up to 60 frames per second, so videos and slides look fluid.
- **Sound from your PC, or your voice.** Share what your computer plays, or talk through a microphone.
- **Privacy.** Share one window only. Add a 4-digit PIN so only your room can join.
- **Fullscreen on phones.** The picture fills the screen and the buttons hide. Pinch to zoom in up to 5 times to read small text.
- **Multi-language UI.** Available in English, Arabic (RTL), German, Spanish, French, Simplified Chinese, and Traditional Chinese on both desktop and web viewer.
- **No internet needed.** Picture and sound go straight from your PC to the devices in the room. A Windows Mobile Hotspot works too.

## Good for

- [Classrooms and labs](https://screentask.eslamx.com/guides/classroom-screen-sharing-offline-lan): the teacher's screen on every student's phone.
- [Meeting rooms](https://screentask.eslamx.com/guides/project-pc-screen-over-ethernet-lan): present with no projector cable or video call.
- [The living room TV](https://screentask.eslamx.com/guides/screen-mirror-laptop-to-tv-without-wifi): open the stream in your smart TV's browser.
- [Places with no router](https://screentask.eslamx.com/guides/share-pc-screen-wifi-hotspot-without-internet): turn on the Windows Mobile Hotspot.
- [Secure offline sites](https://screentask.eslamx.com/guides/air-gapped-secure-screen-sharing-enterprise): nothing leaves the building.

## Viewers cannot connect?

1. Put every device on the same Wi-Fi or network as your PC.
2. Click **Allow** when Windows Firewall asks about ScreenTask.
3. Set your Wi-Fi to a **Private** network in Windows settings.

Still stuck? Read the [troubleshooting guide](https://screentask.eslamx.com/guides/screentask-troubleshooting-connection-ip-port) or [open an issue](https://github.com/EslaMx7/ScreenTask/issues).

## What's new in 3.0

ScreenTask 3 has a new interface on the desktop and in the browser. You get one window for the whole session, a live preview before you share, a page for your viewers, light and dark themes, and a browser viewer that reconnects by itself.

**If you use a PIN, update from version 2.3.** Version 3.0 also protects the picture address and the status details with the PIN. Read the [3.0 release notes](docs/release-notes/v3.0.md) or [what's new in version 3](https://screentask.eslamx.com/v3).

## Free since 2014

ScreenTask has no ads, no paid tier, and no sign-up. The code is public, so anyone can see what the app does. If it helps you, [star the repo](https://github.com/EslaMx7/ScreenTask) or [support it with a donation](https://paypal.me/eslamx7/5).

---

## For developers and IT

### Under the hood

| Part | Technology |
| :--- | :--- |
| App | C# 14, .NET 10 WinForms, single-file publish with embedded web viewer |
| Video | Dual-channel binary WebSockets from embedded Kestrel, 30 to 60 FPS, under 50 ms on a LAN |
| Sound | NAudio WASAPI loopback (system sound) or microphone |
| Viewer | Plain HTML, JS, and CSS with no build step. Fullscreen API, `webkitRequestFullscreen` on iPad, and a `captureStream()` video proxy on iPhone |
| Storage | Frames and audio stay in memory (`ArrayPool<byte>`). The app writes nothing to disk |
| Network | LAN only, no cloud relay, works on air-gapped networks. The only internet call is an update check on GitHub |

### Build from source

Needs Windows 10 (1809+) or 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/EslaMx7/ScreenTask.git
cd ScreenTask
dotnet build -c Release
dotnet test -c Release

# Standalone single-file exe
dotnet publish ScreenTask/ScreenTask.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

Output: `ScreenTask/bin/Release/net10.0-windows10.0.19041.0/win-x64/publish/ScreenTask.exe`

### Verify a download

Each release is built by GitHub Actions from a `v*` tag and ships a [`SHA256SUMS.txt`](https://github.com/EslaMx7/ScreenTask/releases/latest). Compare with `Get-FileHash .\ScreenTask-v3.0-win-x64-standalone.exe`.

### Feedback and contributing

- Bugs and ideas: [GitHub Issues](https://github.com/EslaMx7/ScreenTask/issues), or the feedback command in the three-dot menu of the app (it pre-fills system details).
- Design coverage: see the [workspace tracker](docs/WORKSPACE-TRACKER.md) for each page and its checks.
- Translations: see [docs/TRANSLATING.md](docs/TRANSLATING.md) to improve or add a language.
- Private logs: [support@eslamx.com](mailto:support@eslamx.com)

## License

ScreenTask is free software under the [GNU GPL v3.0](LICENSE).
