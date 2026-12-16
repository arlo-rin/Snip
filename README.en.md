<div align="center">

<img src="assets/icon.png" width="112" alt="Snip">

# Snip

**Fast, lightweight region-capture screenshot tool for Windows — native .NET 8 WPF with a Material Design 3 UI. Left-drag copies instantly; right-drag opens the annotation editor, including system OCR.**

[简体中文](README.md) · [English](README.en.md)

[![Release](https://img.shields.io/github/v/release/arlo-rin/Snip?label=Release&color=3D6783)](https://github.com/arlo-rin/Snip/releases)
[![Platform: Windows 10 / 11](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D4)](https://github.com/arlo-rin/Snip/releases)
[![Built with .NET 8 WPF](https://img.shields.io/badge/Built%20with-.NET%208%20WPF%20%26%20Material%203-512BD4)](https://dotnet.microsoft.com/)
[![DPI: PerMonitorV2](https://img.shields.io/badge/DPI-PerMonitorV2-success)](#highlights)

[**Highlights**](#highlights) ·
[**Quick Start**](#quick-start) ·
[**Controls & Hotkeys**](#controls-and-hotkeys) ·
[**Image Editor**](#image-editor) ·
[**Settings & Requirements**](#settings-and-requirements) ·
[**Building**](#building) ·
[**Architecture**](#architecture) ·
[**Author**](#author)

</div>

---

## <a id="highlights"></a>✨ Highlights

- **Zero-confirmation instant capture** — Press the global hotkey to freeze the virtual desktop. **Release a left-drag to copy straight to the Windows clipboard**, or **release a right-drag to open the annotation editor**. Paste immediately with `Ctrl + V`.
- **Annotation editor** — Rectangle, ellipse, brush, arrow, and text, with three stroke weights and a six-color palette. Hold `Shift` to lock a square, a circle, or a `45°` arrow. Undo / redo, move and delete marks, crop again, save a PNG, or finish and copy back to the clipboard.
- **System OCR** — Extract text inside the editor with the Windows OCR engine and installed language packs. Copy the full result, or click a highlighted line on the image to copy that line.
- **Dual-format lossless clipboard output** — Writes both standard **Bitmap / DIB** and lossless **PNG** streams simultaneously, with automatic retry if the clipboard is temporarily locked.
- **Custom global hotkeys** — Win32 `RegisterHotKey` with modifier combinations (`Ctrl`, `Alt`, `Shift`, `Win`), single keys (`F1`–`F24`, `PrtSc`, `Insert`, `Pause`, `Scroll`), and mouse side buttons (defaults to `Alt + A`), plus conflict detection.
- **Automatic window snapping** — Inspects visible windows in Z-order with a `10 px` edge-snap halo, highlighting hovered windows so a single click captures the whole window.
- **Live pixel magnifier & HEX color picker** — Optional live zoom loupe for pixel-accurate alignment. Press the color picker key during capture (defaults to `C`; a mouse side button can be bound too) to copy the pixel's `#RRGGBB` value.
- **Multi-monitor & mixed-DPI 1:1 precision** — `PerMonitorV2` DPI awareness and `WM_DPICHANGED` handling across negative virtual-screen coordinates and mixed display scales.
- **Material Design 3 UI & system tray** — Four pages (*Capture / Appearance / Settings / About*), System / Light / Dark themes, a focusless Toast, a taskbar-adaptive tray icon, and an M3 tray menu that can edit the latest capture. Recent history keeps up to 12 thumbnails; click one to edit, or re-copy, Save As, and clear.
- **Single-instance & optional PNG archive** — Single-instance activation, close-to-tray residency, `--tray` silent startup, and optional local PNG saving alongside the clipboard copy.

---

## <a id="quick-start"></a>🚀 Quick Start

Download the latest **`Snip.exe`** from [**Releases**](https://github.com/arlo-rin/Snip/releases) and launch it directly:

1. Configure your preferred shortcut in the main window; closing the window hides Snip quietly in the **system tray** by default.
2. Press **`Alt + A`** (or your custom shortcut) anywhere on screen.
3. **Left-drag** to copy a region, or **right-drag** to open it in the editor. **Left-click** a highlighted window to capture it whole, or press **`C`** to copy the cursor pixel's HEX color.
4. Releasing the **left** button copies immediately and shows a short Toast; releasing the **right** button opens the editor.
5. Paste with **`Ctrl + V`**. Press **`Esc`**, or **right-click without dragging**, to cancel.

> **Tray interactions:** Left-click restores the main window, middle-click starts a capture, and right-click opens the Material Design 3 menu (capture now, or edit the latest shot).

---

## <a id="controls-and-hotkeys"></a>⌨️ Controls and Hotkeys

### Shortcut Configuration

Click the keycap recorder on the right side of *Capture → Keyboard shortcuts* to assign a new binding:

| Setting | Default | Notes |
|---|---|---|
| Global capture hotkey | `Alt + A` | Modifier combos, `F1`–`F24`, `PrtSc`, `Ins`, `Pause`, `Scroll`, or a mouse side button |
| Color picker key | `C` | Pressed on the overlay before a drag starts; copies `#RRGGBB`. A mouse side button can be bound |

### Capture Overlay Inputs

| Input | Action |
|---|---|
| **Left drag** | Select a rectangle and copy it on release |
| **Right drag** | Select a rectangle and open it in the editor on release |
| **Left click** | Capture the highlighted snapped window (when window detection is on) |
| **Right click** | Cancel when you have not dragged |
| **Color picker key** (`C` by default) | Sample the pixel under the cursor and copy `#RRGGBB` |
| `Esc` | Cancel the current capture |

### Command Line

```powershell
Snip.exe --tray    # Start minimized directly into the system tray (used by Windows autostart; /tray also accepted)
```

---

## <a id="image-editor"></a>🖼️ Image Editor

Right-drag a region, choose **Edit latest capture** in the tray menu, or click a recent thumbnail to open the editor. Marks are flattened into the image when you copy or save.

| Tool / shortcut | Action |
|---|---|
| Rectangle `R` | Drag a rectangle; hold `Shift` for a square |
| Ellipse `E` | Drag an ellipse; hold `Shift` for a circle |
| Brush `P` | Freehand stroke |
| Arrow `A` | Drag an arrow; hold `Shift` to snap to `45°` |
| Text `T` | Place text on the image |
| OCR `O` | Open the text panel and recognize with installed Windows OCR languages |
| Crop `C` | Crop again: free, `1:1`, `4:3`, or `16:9` |
| Select `V` | Move an existing mark; `Del` removes the selection |
| `Ctrl + Z` / `Ctrl + Y` | Undo / redo |
| `Ctrl + S` | Save as PNG |
| `Ctrl + C` | Copy to the clipboard and keep editing |
| `Enter` | Finish and copy to the clipboard |
| `Esc` | Close the editor |

Click a tool to pick stroke weight (thin / medium / thick) and a color (red, amber, green, blue, white, black). OCR can copy everything at once, or a single highlighted line on the image. Scroll to zoom; hold Space or `Alt` and drag to pan.

---

## <a id="settings-and-requirements"></a>⚙️ Settings and Requirements

<details>
<summary><b>System Requirements & Persistence</b></summary>

- **OS:** Windows 10 / Windows 11 (x64)
- **Runtime:** [.NET 8.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) (the Release single-file binary is framework-dependent)
- **Text recognition:** Windows OCR. A language is available only when its language pack is installed
- **Config file:** `%LocalAppData%\Snip\settings.json`
- **Autostart entry:** Writes `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (`Snip` → `"...\Snip.exe" --tray`) when enabled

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
dotnet build Snip.sln -c Release

# Run the 18-case automated verification suite (hotkeys, DPI mapping, window snap, annotations, crop, OCR, settings, clipboard)
dotnet run --project tests\Snip.Tests\Snip.Tests.csproj -c Release

# Publish single-file EXE (outputs to dist\Snip.exe)
dotnet publish src\Snip\Snip.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

---

## <a id="architecture"></a>🧩 Architecture

```text
Snip.sln                               Solution root
├── assets/
│   └── icon.png                         Brand icon for README
├── src/Snip/
│   ├── App.xaml / App.xaml.cs           App lifecycle, single-instance mutex, hotkey & tray wiring
│   ├── app.manifest                     PerMonitorV2 DPI awareness manifest
│   ├── Assets/Snip.ico                  Multi-size Windows application icon
│   ├── Models/                          AppSettings / HotkeyBinding / CaptureRecord / annotations & crop
│   ├── Native/                          Win32 RegisterHotKey and virtual-desktop / window interop
│   ├── Services/                        Screen capture, window snap, dual-format clipboard, annotation render, Windows OCR, settings & tray
│   ├── Controls/                        Hotkey recorder and editor canvas
│   ├── Theme/                           M3ColorScheme / ThemeManager / M3BrandIcon / control templates
│   └── Views/                           Main window, capture overlay, image editor, toast, and tray menu
└── tests/Snip.Tests/
    └── Program.cs                       18 automated verification checks
```

---

## <a id="author"></a>👤 Author

- Designed & maintained by [@arlo-rin](https://github.com/arlo-rin)
- Related project: [Translator](https://github.com/arlo-rin/Translator) — Native Rust + Material Design 3 instant screen OCR & translation utility
