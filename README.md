<div align="center">

<img src="assets/icon.png" width="112" alt="Snip">

# Snip

**轻量快速的 Windows 全局框选截图工具 —— 基于原生 .NET 8 WPF 与 Material Design 3。左键松开即复制，右键松开进入标注编辑，并可调用系统 OCR 提取文字。**

[简体中文](README.md) · [English](README.en.md)

[![Release](https://img.shields.io/github/v/release/arlo-rin/Snip?label=Release&color=3D6783)](https://github.com/arlo-rin/Snip/releases)
[![Platform: Windows 10 / 11](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D4)](https://github.com/arlo-rin/Snip/releases)
[![Built with .NET 8 WPF](https://img.shields.io/badge/Built%20with-.NET%208%20WPF%20%26%20Material%203-512BD4)](https://dotnet.microsoft.com/)
[![DPI: PerMonitorV2](https://img.shields.io/badge/DPI-PerMonitorV2-success)](#核心特性)

[**核心特性**](#核心特性) ·
[**快速上手**](#快速上手) ·
[**操作与快捷键**](#操作与快捷键) ·
[**图片编辑**](#图片编辑) ·
[**偏好与系统要求**](#偏好与系统要求) ·
[**从源码构建**](#从源码构建) ·
[**项目结构**](#项目结构) ·
[**作者与致谢**](#作者与致谢)

</div>

---

## <a id="核心特性"></a>✨ 核心特性

- **零确认极速框选** —— 全局快捷键冻结全桌面画面后，**左键拖动松开即刻写入 Windows 剪贴板**，**右键拖动松开进入标注编辑**。无需确认按钮，复制后直接 `Ctrl + V` 即可粘贴到微信、QQ、Word 或浏览器。
- **标注编辑器** —— 矩形、圆形、画笔、箭头与文字；三档线宽、六色色板。按住 `Shift` 可锁定正方形、正圆或 `45°` 箭头。支持撤销 / 重做、选中移动与删除、二次裁切、另存 PNG，以及完成并复制回剪贴板。
- **系统 OCR 提取文字** —— 编辑器内调用 Windows 自带 OCR 与已安装的语言包。可复制全部识别结果，也可点击画面上的文字行复制单行。
- **双格式无损剪贴板写入** —— 截图完成同时向剪贴板写入通用 **Bitmap / DIB** 与无损 **PNG** 字节流，并内置剪贴板占用自动重试，兼顾各类旧版桌面客户端与现代富文本编辑器。
- **全局自定义快捷键** —— 通过 Win32 `RegisterHotKey` 全局监听，支持 `Ctrl` / `Alt` / `Shift` / `Win` 组合键，`F1`–`F24`、`PrtSc`、`Insert`、`Pause`、`Scroll` 单键，以及鼠标侧键（默认 `Alt + A`）；热键被占用时会提示冲突。
- **窗口自动识别与边缘吸附** —— 按窗口 Z 序实时探测光标所处可见窗口边界及边缘 `10 px` 吸附热区并高亮边框，单击即可直接截取整个窗口。
- **实时像素放大镜与一键取色** —— 框选时可选显示实时像素放大镜以精准对齐像素边缘；截图状态下按下取色键（默认 `C`，也可绑定鼠标侧键）即可复制光标处像素的 `#RRGGBB` HEX 色值。
- **多屏与混合 DPI 1:1 精准裁剪** —— 清单开启 `PerMonitorV2` DPI 感知并拦截多屏 `WM_DPICHANGED` 缩放偏移，跨多显示器、负坐标虚拟桌面与不同缩放比例下仍保持物理像素级精准映射。
- **Material Design 3 外观与托盘交互** —— 「截图 / 外观 / 设置 / 关于」四页导航，「跟随系统 / 浅色 / 深色」三套主题；不抢焦点的 Toast、随任务栏深浅切换的托盘图标、M3 托盘菜单（含编辑最近一张截图），以及最近 12 条截图的缩略图。点击缩略图进入编辑，也可重复制、另存为或一键清空。
- **单实例驻留与自动归档** —— 重复启动自动唤醒主窗口、关闭隐藏至托盘、`--tray` 开机静默自启，以及复制到剪贴板的同时可选自动留存本地 PNG。

---

## <a id="快速上手"></a>🚀 快速上手

前往本仓库的 [**Releases**](https://github.com/arlo-rin/Snip/releases) 页面下载最新 **`Snip.exe`**，双击即可运行：

1. 启动后可在主界面设置快捷键，关闭窗口后程序会默认在 **系统托盘** 静默驻留。
2. 在桌面任意位置按下 **`Alt + A`**（或你自定义的快捷键）。
3. **左键拖动**框选并复制，或**右键拖动**框选后进入编辑；也可**左键单击**高亮窗口直接截取整窗，或按 **`C`** 复制光标处 HEX 色值。
4. 左键**松开**后截图立即写入剪贴板，右下角显示悬浮预览；右键松开则打开编辑器。
5. 切换到目标应用按 **`Ctrl + V`** 粘贴。截图过程中按 **`Esc`**，或**单击右键**（不拖动）取消。

> **托盘交互**：左键单击托盘图标打开或唤醒主窗口；中键单击直接触发截图；右键弹出 Material Design 3 快捷菜单，可立即截图或编辑最近一张。

---

## <a id="操作与快捷键"></a>⌨️ 操作与快捷键

### 快捷键配置

可在主界面 **截图 → 键盘快捷键** 中点击右侧键帽直接录制新按键：

| 快捷键项 | 默认按键 | 说明 |
|---|---|---|
| 全局截图快捷键 | `Alt + A` | 支持修饰键组合、`F1`–`F24`、`PrtSc`、`Ins`、`Pause`、`Scroll`，或鼠标侧键 |
| 截图时取色按键 | `C` | 遮罩激活且尚未开始拖动时按下，立即取色并复制 `#RRGGBB`；也可绑定鼠标侧键 |

### 截图遮罩交互

| 按键 / 操作 | 说明 |
|---|---|
| **左键拖动** | 自由框选矩形区域，松开鼠标立即复制到剪贴板 |
| **右键拖动** | 自由框选矩形区域，松开鼠标进入标注编辑器 |
| **左键单击** | 窗口自动识别开启且边缘高亮时，直接截取整个窗口 |
| **单击右键** | 未拖动时取消本次截图 |
| **取色键**（默认 `C`） | 采集光标所在物理像素的 `#RRGGBB` 并复制 |
| `Esc` | 取消本次截图 |

### 命令行参数

```powershell
Snip.exe --tray    # 启动后隐藏主窗口，直接静默驻留系统托盘（开机自启使用，/tray 同效）
```

---

## <a id="图片编辑"></a>🖼️ 图片编辑

右键框选、托盘菜单「编辑最近截图」，或点击主界面最近截图缩略图，都会打开编辑器。标注会在复制或另存时合成进图片。

| 工具 / 快捷键 | 说明 |
|---|---|
| 矩形 `R` | 拖动绘制矩形；按住 `Shift` 锁定正方形 |
| 圆形 `E` | 拖动绘制椭圆；按住 `Shift` 锁定正圆 |
| 画笔 `P` | 自由笔迹 |
| 箭头 `A` | 拖动绘制箭头；按住 `Shift` 按 `45°` 对齐 |
| 文字 `T` | 在画面上放置文字 |
| 识字 `O` | 打开 OCR 侧栏，使用系统已安装的语言包识别文字 |
| 裁切 `C` | 二次裁切，比例可选自由、`1:1`、`4:3`、`16:9` |
| 选择 `V` | 移动已有标注；`Del` 删除选中项 |
| `Ctrl + Z` / `Ctrl + Y` | 撤销 / 重做 |
| `Ctrl + S` | 另存为 PNG |
| `Ctrl + C` | 复制到剪贴板并继续编辑 |
| `Enter` | 完成编辑并复制到剪贴板 |
| `Esc` | 关闭编辑器 |

点击工具按钮可展开线宽（细 / 中 / 粗）和色板（红、黄、绿、蓝、白、黑）。OCR 结果可一键复制全部，也可点击画面上的高亮文字行复制单行。滚轮缩放，空格或 `Alt` 拖动画布。

---

## <a id="偏好与系统要求"></a>⚙️ 偏好与系统要求

<details>
<summary><b>系统要求与配置存储</b></summary>

- **操作系统**：Windows 10 / Windows 11（x64）
- **运行时环境**：[.NET 8.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)（Releases 单文件包为框架依赖构建）
- **文字识别**：使用系统 Windows OCR。未安装对应语言包时，该语言无法识别
- **配置文件路径**：`%LocalAppData%\Snip\settings.json`
- **开机自启项**：开启「随 Windows 开机自动启动」后会写入 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`（键名 `Snip`，参数 `--tray`）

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
dotnet build Snip.sln -c Release

# 运行自动化测试套件（快捷键、DPI 映射、窗口吸附、标注几何、裁切、OCR、配置读写、剪贴板双格式等，共 18 项）
dotnet run --project tests\Snip.Tests\Snip.Tests.csproj -c Release

# 发布单文件 EXE（输出至 dist\Snip.exe）
dotnet publish src\Snip\Snip.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

---

## <a id="项目结构"></a>🧩 项目结构

```text
Snip.sln                               解决方案文件
├── assets/
│   └── icon.png                         README 品牌图标
├── src/Snip/
│   ├── App.xaml / App.xaml.cs           应用入口、单实例唤醒（Mutex）、全局热键与托盘调度
│   ├── app.manifest                     PerMonitorV2 高 DPI 感知清单
│   ├── Assets/Snip.ico                  Windows 多尺寸应用图标
│   ├── Models/                          AppSettings / HotkeyBinding / CaptureRecord / 标注与裁切模型
│   ├── Native/                          Win32 RegisterHotKey 与虚拟桌面/窗口句柄互操作
│   ├── Services/                        桌面截图、窗口探测、双格式剪贴板、标注渲染、Windows OCR、配置与托盘
│   ├── Controls/                        快捷键录制键帽、编辑画布
│   ├── Theme/                           M3ColorScheme / ThemeManager / M3BrandIcon / 控件样式
│   └── Views/                           主界面、全屏截图遮罩、图片编辑器、Toast 与 M3 托盘菜单
└── tests/Snip.Tests/
    └── Program.cs                       18 项自动化验证测试套件
```

---

## <a id="作者与致谢"></a>👤 作者与致谢

- 作者与维护：[@arlo-rin](https://github.com/arlo-rin)
- 相关项目：[Translator](https://github.com/arlo-rin/Translator) —— 原生 Rust + Material Design 3 屏幕 OCR 即时翻译工具
