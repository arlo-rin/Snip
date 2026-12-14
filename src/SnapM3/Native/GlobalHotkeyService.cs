using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using SnapM3.Models;

namespace SnapM3.Native;

public sealed class GlobalHotkeyService : IDisposable
{
    private const int HotkeyId = 0x534D; // "SM"
    private readonly HwndSource _messageWindow;
    private HotkeyBinding? _activeBinding;
    private bool _isRegistered;
    private bool _isPaused;
    private bool _disposed;

    public event EventHandler? HotkeyTriggered;

    public bool IsRegistered => _isRegistered;
    public HotkeyBinding? ActiveBinding => _activeBinding;

    public GlobalHotkeyService()
    {
        var parameters = new HwndSourceParameters("SnapM3_HotkeySink")
        {
            Width = 0,
            Height = 0,
            PositionX = 0,
            PositionY = 0,
            ParentWindow = Win32Interop.HWND_MESSAGE,
            WindowStyle = 0
        };

        _messageWindow = new HwndSource(parameters);
        _messageWindow.AddHook(WndProc);
    }

    public bool TryRegister(HotkeyBinding binding, out string? errorMessage)
    {
        errorMessage = null;
        if (!binding.IsValid())
        {
            errorMessage = "无效的快捷键组合，请包含修饰键（如 Ctrl / Alt / Shift）或使用 F1–F24 / PrtSc。";
            return false;
        }

        UnregisterInternal();
        _activeBinding = binding.Clone();

        if (_isPaused)
        {
            return true;
        }

        return RegisterInternal(binding, out errorMessage);
    }

    public void Pause()
    {
        if (_isPaused) return;
        _isPaused = true;
        UnregisterInternal();
    }

    public bool Resume(out string? errorMessage)
    {
        errorMessage = null;
        if (!_isPaused) return _isRegistered;
        _isPaused = false;

        if (_activeBinding is null) return false;
        return RegisterInternal(_activeBinding, out errorMessage);
    }

    private bool RegisterInternal(HotkeyBinding binding, out string? errorMessage)
    {
        errorMessage = null;
        uint modifiers = (uint)binding.Modifiers | Win32Interop.MOD_NOREPEAT;
        bool ok = Win32Interop.RegisterHotKey(_messageWindow.Handle, HotkeyId, modifiers, binding.VirtualKey);
        if (ok)
        {
            _isRegistered = true;
            return true;
        }

        int win32Err = Marshal.GetLastWin32Error();
        _isRegistered = false;
        errorMessage = win32Err == 1409 // ERROR_HOTKEY_ALREADY_REGISTERED
            ? $"快捷键 {binding.ToDisplayString()} 已被其他程序占用，请更换组合。"
            : $"无法注册全局快捷键 {binding.ToDisplayString()} (错误码 {win32Err})。";
        return false;
    }

    private void UnregisterInternal()
    {
        if (_isRegistered && _messageWindow.Handle != IntPtr.Zero)
        {
            Win32Interop.UnregisterHotKey(_messageWindow.Handle, HotkeyId);
            _isRegistered = false;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Interop.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            HotkeyTriggered?.Invoke(this, EventArgs.Empty);
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UnregisterInternal();
        _messageWindow.RemoveHook(WndProc);
        _messageWindow.Dispose();
    }
}
