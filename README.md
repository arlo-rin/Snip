<div align="center">

<img src="assets/icon.svg" width="112" alt="Snip">

# Snip

**轻量快速的 Windows 全局框选截图工具 —— 基于原生 .NET 8 WPF 构建，采用 Material Design 3 界面设计。**

[简体中文](README.md) · [English](README.en.md)

[![Release](https://img.shields.io/github/v/release/arlo-rin/Snip?label=Release&color=3D6783)](https://github.com/arlo-rin/Snip/releases)
[![Platform: Windows 10 / 11](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D4)](https://github.com/arlo-rin/Snip/releases)
[![Built with .NET 8 WPF](https://img.shields.io/badge/Built%20with-.NET%208%20WPF%20%26%20Material%203-512BD4)](https://dotnet.microsoft.com/)
[![DPI: PerMonitorV2](https://img.shields.io/badge/DPI-PerMonitorV2-success)](#核心特性)

[**核心特性**](#核心特性) ·
[**快速上手**](#快速上手) ·
[**操作与快捷键**](#操作与快捷键) ·
[**偏好与系统要求**](#偏好与系统要求) ·
[**从源码构建**](#从源码构建) ·
[**项目结构**](#项目结构) ·
[**作者与致谢**](#作者与致谢)

</div>

---

## <a id="核心特性"></a>✨ 核心特性

- **零确认极速框选** —— 全局快捷键冻结全桌面画面后，左键拖动框选任意区域，**松开鼠标即刻写入 Windows 剪贴板**，无需点击确认按钮，直接 `Ctrl + V` 即可粘贴到微信、QQ、Word 或浏览器中。
- **双格式无损剪贴板写入** —— 截图完成同时向剪贴板写入通用 **Bitmap / DIB** 与无损 **PNG** 字节流，并内置剪贴板占用自动重试，兼顾各类旧版桌面客户端与现代富文本编辑器。
- **全局自定义快捷键** —— 通过 Win32 `RegisterHotKey` 全局监听，支持 `Ctrl` / `Alt` / `Shift` / `Win` 组合键，以及 `F1`–`F24`、`PrtSc`、`Insert`、`Pause`、`Scroll` 单键直绑（默认 `Alt + A`）；支持与其它程序的热键冲突自动提示。
- **窗口自动识别与边缘吸附** —— 按窗口 Z 序实时探测光标所处可见窗口边界及边缘 `10 px` 吸附热区并高亮边框，单击即可直接截取整个窗口。
- **实时像素放大镜与一键取色** —— 框选时可选显示实时像素放大镜以精准对齐像素边缘；截图状态下按下取色键（默认 `C`）即可直接复制光标处像素的 `#RRGGBB` HEX 色值到剪贴板。
- **多屏与混合 DPI 1:1 精准裁剪** —— 清单开启 `PerMonitorV2` DPI 感知并拦截多屏 `WM_DPICHANGED` 缩放偏移，跨多显示器、负坐标虚拟桌面与不同缩放比例下仍保持物理像素级精准映射。
- **Material Design 3 外观与托盘交互** —— 提供「截图 / 外观 / 设置 / 关于」四页导航与「跟随系统 / 浅色模式 / 深色模式」三套主题；配备不抢占焦点的悬浮 Toast 预览提示、随系统任务栏深浅切换的透明线条托盘图标、M3 风格托盘右键菜单，以及最近 12 条截图的缩略图预览、重复制、另存为与一键清空。
- **单实例驻留与自动归档** —— 支持重复启动自动唤醒主窗口、关闭隐藏至托盘、`--tray` 开机静默自启，以及剪贴板复制的同时可选自动留存本地高清 PNG 副本。

---

## <a id="快速上手"></a>🚀 快速上手

前往本仓库的 [**Releases**](https://github.com/arlo-rin/Snip/releases) 页面下载最新 **`Snip.exe`**，双击即可运行：

1. 启动后可在主界面设置快捷键，关闭窗口后程序会默认在 **系统托盘** 静默驻留。
2. 在桌面任意位置按下 **`Alt + A`**（或你自定义的快捷键）。
3. **拖动左键**框选任意区域，或**左键单击**自动高亮吸附的目标窗口（也可按 **`C`** 直接复制光标处 HEX 色值）。
4. **松开鼠标**后截图立即写入剪贴板，右下角显示悬浮预览提示。
5. 切换到目标应用直接按 **`Ctrl + V`** 粘贴；截图过程中按 **`Esc`** 或**鼠标右键**随时取消。

> **托盘交互**：左键单击托盘图标打开或唤醒主窗口；中键单击直接触发截图；右键弹出 Material Design 3 快捷菜单。

---

## <a id="操作与快捷键"></a>⌨️ 操作与快捷键

### 快捷键配置

可在主界面 **截图 → 键盘快捷键** 中点击右侧键帽直接录制新按键：

| 快捷键项 | 默认按键 | 说明 |
|---|---|---|
| 全局截图快捷键 | `Alt + A` | 支持任意修饰键组合，或单独绑定 `F1`–`F24`、`PrtSc`、`Ins`、`Pause`、`Scroll` |
| 截图时取色按键 | `C` | 在框选截图遮罩激活期间按下，立即取色并复制 `#RRGGBB` 色值 |

### 截图遮罩交互

| 按键 / 操作 | 说明 |
|---|---|
| **左键拖动** | 自由框选矩形区域，松开鼠标立即复制到剪贴板 |
| **左键单击** | 当窗口自动识别开启且边缘高亮吸附时，直接截取整个窗口 |
| **取色键**（默认 `C`） | 采集光标所在物理像素的 `#RRGGBB` HEX 色值并复制 |
| `Esc` / **鼠标右键** | 取消本次截图操作 |

### 命令行参数

```powershell
Snip.exe --tray    # 启动后隐藏主窗口，直接静默驻留系统托盘（开机自启使用，/tray 同效）
```

---

## <a id="偏好与系统要求"></a>⚙️ 偏好与系统要求

<details>
<summary><b>系统要求与配置存储</b></summary>

- **操作系统**：Windows 10 / Windows 11（x64）
- **运行时环境**：[.NET 8.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)（Releases 单文件包为框架依赖构建）
- **配置文件路径**：`%LocalAppData%\SnapM3\settings.json`
- **开机自启项**：开启「随 Windows 开机自动启动」后会写入 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`（键名 `SnapM3`，参数 `--tray`）

</details>

<details>
<summary><b>主要偏好设置项</b></summary>

- **常规与驻留**：关闭后隐藏到系统托盘（默认开启）、随 Windows 开机自动启动（默认关闭）
- **截图体验**：复制后显示悬浮预览提示 Toast（默认开启）、框选时显示像素放大镜（默认开启）、自动识别窗口并吸附框选（默认开启）、截图包含鼠标指针（默认关闭）、截图时自动隐藏主窗口（默认开启）
- **自动保存**：复制的同时自动保存 `Snip_yyyyMMdd_HHmmss_fff.png` 至本地目录（默认关闭，默认路径为 `%UserProfile%\Pictures\Snip`）

</details>

---

## <a id="从源码构建"></a>🛠️ 从源码构建

### 环境依赖

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)（Windows 桌面目标）

### 编译、测试与发布

```powershell
# 编译 Release 版本
dotnet build SnapM3.sln -c Release

# 运行自动化测试套件（快捷键校验、DPI 坐标映射、窗口吸附、M3 色彩对比度、配置读写、Win32 热键与剪贴板双格式等）
dotnet run --project tests\SnapM3.Tests\SnapM3.Tests.csproj -c Release

# 发布单文件 EXE（输出至 dist\Snip.exe）
dotnet publish src\SnapM3\SnapM3.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

---

## <a id="项目结构"></a>🧩 项目结构

```text
SnapM3.sln                               解决方案文件
├── assets/
│   └── icon.svg                         README 品牌图标矢量稿
├── src/SnapM3/
│   ├── App.xaml / App.xaml.cs           应用入口、单实例唤醒（Mutex）、全局热键与托盘调度
│   ├── app.manifest                     PerMonitorV2 高 DPI 感知清单
│   ├── Assets/SnapM3.ico                Windows 多尺寸应用图标
│   ├── Models/                          AppSettings / HotkeyBinding / CaptureRecord
│   ├── Native/                          Win32 RegisterHotKey 与虚拟桌面/窗口句柄互操作
│   ├── Services/                        桌面截图、Z 序窗口探测、双格式剪贴板、配置与托盘服务
│   ├── Controls/                        HotkeyRecorderControl 按键录制键帽控件
│   ├── Theme/                           M3ColorScheme / ThemeManager / M3BrandIcon / 控件样式
│   └── Views/                           主界面、全屏截图遮罩、Toast 悬浮提示与 M3 托盘菜单
└── tests/SnapM3.Tests/
    └── Program.cs                       12 项自动化验证测试套件
```

---

## <a id="作者与致谢"></a>👤 作者与致谢

- 作者与维护：[@arlo-rin](https://github.com/arlo-rin)
- 相关项目：[Screen Translator](https://github.com/arlo-rin/Translator) —— 原生 Rust + Material Design 3 屏幕 OCR 即时翻译工具
