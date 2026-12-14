<div align="center">

<img src="assets/icon.svg" width="112" alt="Snip">

# Snip

**Fast, lightweight region-capture screenshot tool for Windows — built in native .NET 8 WPF with a Material Design 3 UI.**

[简体中文](README.md) · [English](README.en.md)

[![Release](https://img.shields.io/github/v/release/arlo-rin/Snip?label=Release&color=3D6783)](https://github.com/arlo-rin/Snip/releases)
[![Platform: Windows 10 / 11](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D4)](https://github.com/arlo-rin/Snip/releases)
[![Built with .NET 8 WPF](https://img.shields.io/badge/Built%20with-.NET%208%20WPF%20%26%20Material%203-512BD4)](https://dotnet.microsoft.com/)
[![DPI: PerMonitorV2](https://img.shields.io/badge/DPI-PerMonitorV2-success)](#highlights)

[**Highlights**](#highlights) ·
[**Quick Start**](#quick-start) ·
[**Controls & Hotkeys**](#controls-and-hotkeys) ·
[**Settings & Requirements**](#settings-and-requirements) ·
[**Building**](#building) ·
[**Architecture**](#architecture) ·
[**Author**](#author)

</div>

---

## <a id="highlights"></a>✨ Highlights

- **Zero-confirmation instant capture** — Press the global hotkey to freeze the virtual desktop, drag any rectangle, and **releasing the mouse button copies straight to the Windows clipboard** with no confirmation click required. Paste immediately with `Ctrl + V`.
- **Dual-format lossless clipboard output** — Writes both standard **Bitmap / DIB** and lossless **PNG** streams simultaneously with automatic retry if the clipboard is temporarily locked.
- **Custom global hotkeys** — Powered by Win32 `RegisterHotKey`; supports modifier combinations (`Ctrl`, `Alt`, `Shift`, `Win`) as well as single-key bindings for `F1`–`F24`, `PrtSc`, `Insert`, `Pause`, and `Scroll` (defaults to `Alt + A`) with conflict detection.
- **Automatic window snapping** — Inspects visible windows in Z-order with a `10 px` edge-snap halo, highlighting hovered windows so a single click captures the whole window.
- **Live pixel magnifier & HEX color picker** — Optional live zoom loupe for pixel-accurate alignment; press your color picker key (defaults to `C`) during capture to copy the pixel's `#RRGGBB` HEX value directly.
- **Multi-monitor & mixed-DPI 1:1 precision** — Manifests `PerMonitorV2` DPI awareness and handles `WM_DPICHANGED` across negative virtual screen coordinates and mixed display scales.
- **Material Design 3 UI & system tray** — Four-tab navigation (*Capture / Appearance / Settings / About*), System / Light / Dark themes, focusless bottom-right Toast preview notifications, taskbar-adaptive monochrome tray icon, M3 tray menu, and recent capture history (up to 12 items) with preview modal, re-copy, Save As, and one-click clear.
- **Single-instance & optional PNG archive** — Enforces single-instance activation, close-to-tray background residency, `--tray` silent startup, and optional automatic local PNG saving alongside clipboard copy.

---

## <a id="quick-start"></a>🚀 Quick Start

Download the latest **`Snip.exe`** from [**Releases**](https://github.com/arlo-rin/Snip/releases) and launch it directly:

1. Configure your preferred shortcut in the main window; closing the window hides Snip quietly in the **system tray** by default.
2. Press **`Alt + A`** (or your custom shortcut) anywhere on screen.
3. **Drag** to select any region, or **left-click** a highlighted snapped window (or press **`C`** to copy the cursor pixel's HEX color).
4. **Release** the mouse button — the image is copied immediately and shown in a brief Toast preview.
5. Paste anywhere with **`Ctrl + V`**, or press **`Esc`** / **right-click** to cancel.

> **Tray interactions:** Left-click restores the main window, middle-click triggers capture directly, and right-click opens the Material Design 3 quick menu.

---

## <a id="controls-and-hotkeys"></a>⌨️ Controls and Hotkeys

### Shortcut Configuration

Click the keycap recorder on the right side of *Capture → Keyboard shortcuts* to assign a new binding:

| Setting | Default | Notes |
|---|---|---|
| Global capture hotkey | `Alt + A` | Supports modifier combos or single-key `F1`–`F24`, `PrtSc`, `Ins`, `Pause`, `Scroll` |
| Color picker key | `C` | Pressed while the capture overlay is open to copy `#RRGGBB` HEX |

### Capture Overlay Inputs

| Input | Action |
|---|---|
| **Left drag** | Select a custom rectangle and copy on release |
| **Left click** | Capture the highlighted snapped window directly (when window detection is enabled) |
| **Color picker key** (`C` by default) | Sample the pixel under the cursor and copy `#RRGGBB` to clipboard |
| `Esc` / **Right click** | Cancel the current capture |

### Command Line

```powershell
Snip.exe --tray    # Start minimized directly into the system tray (used by Windows autostart; /tray also accepted)
```

---

## <a id="settings-and-requirements"></a>⚙️ Settings and Requirements

<details>
<summary><b>System Requirements & Persistence</b></summary>

- **OS:** Windows 10 / Windows 11 (x64)
- **Runtime:** [.NET 8.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) (Release single-file binary is framework-dependent)
- **Config file:** `%LocalAppData%\SnapM3\settings.json`
- **Autostart entry:** Writes `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (`SnapM3` → `"...\Snip.exe" --tray`) when enabled

</details>

<details>
<summary><b>Available Preferences</b></summary>

- **General & Tray:** Hide to system tray on close (on by default), Start with Windows (off by default)
- **Capture Experience:** Show Toast preview on copy (on), Show pixel magnifier (on), Auto window detection & edge snapping (on), Include mouse cursor (off), Auto-hide main window during capture (on)
- **Auto-Save:** Automatically save `Snip_yyyyMMdd_HHmmss_fff.png` locally alongside clipboard copy (off by default; defaults to `%UserProfile%\Pictures\Snip`)

</details>

---

## <a id="building"></a>🛠️ Building from Source

### Prerequisites

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows

### Build, Test & Publish

```powershell
# Build Release configuration
dotnet build SnapM3.sln -c Release

# Run the 12-case automated verification suite
dotnet run --project tests\SnapM3.Tests\SnapM3.Tests.csproj -c Release

# Publish single-file EXE (outputs to dist\Snip.exe)
dotnet publish src\SnapM3\SnapM3.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

---

## <a id="architecture"></a>🧩 Architecture

```text
SnapM3.sln                               Solution root
├── assets/
│   └── icon.svg                         Vector brand icon for README
├── src/SnapM3/
│   ├── App.xaml / App.xaml.cs           App lifecycle, single-instance mutex, hotkey & tray wiring
│   ├── app.manifest                     PerMonitorV2 DPI awareness manifest
│   ├── Assets/SnapM3.ico                Multi-size Windows application icon
│   ├── Models/                          AppSettings / HotkeyBinding / CaptureRecord
│   ├── Native/                          Win32 RegisterHotKey & virtual desktop / window Z-order interop
│   ├── Services/                        Screen capture, window snap geometry, dual-format clipboard, settings & tray
│   ├── Controls/                        HotkeyRecorderControl interactive keycap control
│   ├── Theme/                           M3ColorScheme / ThemeManager / M3BrandIcon / control templates
│   └── Views/                           MainWindow, CaptureOverlayWindow, ToastNotificationWindow & TrayMenuWindow
└── tests/SnapM3.Tests/
    └── Program.cs                       12 automated verification checks
```

---

## <a id="author"></a>👤 Author

- Designed & maintained by [@arlo-rin](https://github.com/arlo-rin)
- Related project: [Screen Translator](https://github.com/arlo-rin/Translator) — Native Rust + Material Design 3 instant screen OCR & translation utility
