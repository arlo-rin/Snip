# Snip

基于 **Material Design 3** 设计语言开发的 Windows 原生全局快捷框选截图工具（.NET 8 WPF）。

## 核心特性

- **全局自定义快捷键**：通过 Win32 `RegisterHotKey` 全局监听，支持任意修饰键组合（如 `Alt + A`、`Ctrl + Shift + A`）以及 `F1–F24`、`PrtSc` 等单键触发，点击右上角键帽即可录入新快捷键并检测热键冲突。
- **零确认极速框选**：按下快捷键冻结屏幕，拖动左键框选任意区域，**松开鼠标即刻写入 Windows 剪贴板**（同时写入 DIB 与 PNG 格式），无需点击确认按钮，直接 `Ctrl + V` 即可粘贴到微信、QQ、Word、浏览器等任意应用。
- **自动窗口吸附框选**：鼠标悬停或靠近窗口边缘时，自动识别可见窗口层级边界并高亮框选范围，单击即可直接截取整个窗口。
- **像素放大镜与自定义取色**：框选时可选显示实时像素放大镜以精准对齐边缘；按下自定义取色键（默认 `C`）可直接复制光标处像素的 `#RRGGBB` HEX 色值；按 `Esc` 或点击右键随时取消。
- **多屏与高 DPI 精准适配**：启用 `PerMonitorV2` DPI 感知，支持跨多显示器、负坐标虚拟桌面与混合缩放比例 1:1 物理像素级截取。
- **Material Design 3 外观与托盘交互**：支持「跟随系统」「浅色模式」「深色模式」三种主题；配备无焦点悬浮 Toast 预览提示、透明自适应深浅色系统托盘线条图标、M3 风格托盘右键菜单，以及最近截图缩略图预览、重复制、另存为与一键清空。
- **后台驻留与自启**：支持关闭窗口隐藏至系统托盘、开机静默自启（`--tray`）、单实例运行与可选本地 PNG 自动保存目录。

## 下载使用

前往本仓库的 [Releases](../../releases) 页面下载最新的 **`Snip.exe`**，双击即可运行（需要 Windows .NET 8 Desktop Runtime）。

## 本地构建与测试

```powershell
# 编译解决方案
dotnet build SnapM3.sln -c Release

# 运行自动化测试（快捷键校验、高 DPI 坐标映射、窗口吸附、主题生成、剪贴板与热键服务等）
.\tests\SnapM3.Tests\bin\Release\net8.0-windows\SnapM3.Tests.exe

# 发布单文件 EXE
dotnet publish src\SnapM3\SnapM3.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```
