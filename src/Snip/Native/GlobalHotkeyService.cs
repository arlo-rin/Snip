using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Snip.Models;

namespace Snip.Native;

public sealed class GlobalHotkeyService : IDisposable
{
    private const int HotkeyId = 0x534D; // "SM"
    private readonly HwndSource _messageWindow;
    private readonly Win32Interop.LowLevelMouseProc _mouseHookProc;
    private IntPtr _mouseHookHandle;
    private uint _swallowXButtonUpVk;
    private HotkeyBinding? _activeBinding;
    private bool _isRegistered;
    private bool _isPaused;
    private bool _disposed;

    public event EventHandler? HotkeyTriggered;

    public bool IsRegistered => _isRegistered;
    public HotkeyBinding? ActiveBinding => _activeBinding;

    public GlobalHotkeyService()
    {
        var parameters = new HwndSourceParameters("Snip_HotkeySink")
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
        _mouseHookProc = MouseHookCallback;
    }

    public bool TryRegister(HotkeyBinding binding, out string? errorMessage)
    {
        errorMessage = null;
        if (!binding.IsValid())
        {
            errorMessage = "无效的快捷键组合，请包含修饰键（如 Ctrl / Alt / Shift）或使用 F1–F24 / PrtSc / 鼠标侧键。";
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
        if (binding.IsMouseButton)
        {
            IntPtr hMod = Win32Interop.GetModuleHandle(null);
            _mouseHookHandle = Win32Interop.SetWindowsHookEx(Win32Interop.WH_MOUSE_LL, _mouseHookProc, hMod, 0);
            if (_mouseHookHandle != IntPtr.Zero)
            {
                _isRegistered = true;
                return true;
            }

            int hookErr = Marshal.GetLastWin32Error();
            _isRegistered = false;
            errorMessage = $"无法注册鼠标侧键 {binding.ToDisplayString()} (错误码 {hookErr})。";
            return false;
        }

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
        _swallowXButtonUpVk = 0;
        if (_mouseHookHandle != IntPtr.Zero)
        {
            Win32Interop.UnhookWindowsHookEx(_mouseHookHandle);
            _mouseHookHandle = IntPtr.Zero;
        }
        if (_isRegistered && _messageWindow.Handle != IntPtr.Zero)
        {
            Win32Interop.UnregisterHotKey(_messageWindow.Handle, HotkeyId);
        }
        _isRegistered = false;
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _isRegistered && !_isPaused && _activeBinding is { IsMouseButton: true } binding)
        {
            int msg = wParam.ToInt32();
            if (msg == Win32Interop.WM_XBUTTONDOWN)
            {
                var info = Marshal.PtrToStructure<Win32Interop.MSLLHOOKSTRUCT>(lParam);
                uint xButton = (info.mouseData >> 16) & 0xFFFF;
                uint vk = xButton == 1 ? HotkeyBinding.VkXButton1
                        : xButton == 2 ? HotkeyBinding.VkXButton2
                        : 0;
                if (vk == binding.VirtualKey && GetCurrentModifiers() == binding.Modifiers)
                {
                    _swallowXButtonUpVk = vk;
                    Win32Interop.PostMessage(_messageWindow.Handle, Win32Interop.WM_APP_MOUSE_HOTKEY, new IntPtr(HotkeyId), IntPtr.Zero);
                    return new IntPtr(1);
                }
            }
            else if (msg == Win32Interop.WM_XBUTTONUP && _swallowXButtonUpVk != 0)
            {
                var info = Marshal.PtrToStructure<Win32Interop.MSLLHOOKSTRUCT>(lParam);
                uint xButton = (info.mouseData >> 16) & 0xFFFF;
                uint vk = xButton == 1 ? HotkeyBinding.VkXButton1
                        : xButton == 2 ? HotkeyBinding.VkXButton2
                        : 0;
                if (vk == _swallowXButtonUpVk)
                {
                    _swallowXButtonUpVk = 0;
                    return new IntPtr(1);
                }
            }
        }

        return Win32Interop.CallNextHookEx(_mouseHookHandle, nCode, wParam, lParam);
    }

    private static HotkeyModifiers GetCurrentModifiers()
    {
        var mods = HotkeyModifiers.None;
        if ((Win32Interop.GetAsyncKeyState(Win32Interop.VK_CONTROL) & 0x8000) != 0)
            mods |= HotkeyModifiers.Control;
        if ((Win32Interop.GetAsyncKeyState(Win32Interop.VK_MENU) & 0x8000) != 0)
            mods |= HotkeyModifiers.Alt;
        if ((Win32Interop.GetAsyncKeyState(Win32Interop.VK_SHIFT) & 0x8000) != 0)
            mods |= HotkeyModifiers.Shift;
        if ((Win32Interop.GetAsyncKeyState(Win32Interop.VK_LWIN) & 0x8000) != 0 ||
            (Win32Interop.GetAsyncKeyState(Win32Interop.VK_RWIN) & 0x8000) != 0)
            mods |= HotkeyModifiers.Win;
        return mods;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if ((msg == Win32Interop.WM_HOTKEY || msg == Win32Interop.WM_APP_MOUSE_HOTKEY) && wParam.ToInt32() == HotkeyId)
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
