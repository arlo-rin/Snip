using System;
using System.Drawing;
using System.Windows.Forms;
using Snip.Native;
using Snip.Theme;
using Snip.Views;

namespace Snip.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private Icon? _currentIcon;
    private TrayMenuWindow? _activeMenu;
    private string _hotkeyDisplay = string.Empty;
    private bool _disposed;

    public event EventHandler? CaptureRequested;
    public event EventHandler? EditLatestRequested;
    public event EventHandler? OpenMainWindowRequested;
    public event EventHandler? ExitRequested;

    public Func<bool>? CanEditLatestProvider { get; set; }

    public TrayIconService()
    {
        _currentIcon = M3BrandIcon.CreateAppTrayIcon();

        _notifyIcon = new NotifyIcon
        {
            Icon = _currentIcon,
            Text = "Snip",
            Visible = true
        };

        _notifyIcon.MouseUp += (_, e) =>
        {
            if (_disposed) return;

            if (e.Button == MouseButtons.Right)
            {
                ShowMaterialContextMenu();
            }
            else if (e.Button == MouseButtons.Left)
            {
                _activeMenu?.DismissImmediately();
                OpenMainWindowRequested?.Invoke(this, EventArgs.Empty);
            }
            else if (e.Button == MouseButtons.Middle)
            {
                _activeMenu?.DismissImmediately();
                CaptureRequested?.Invoke(this, EventArgs.Empty);
            }
        };
    }

    private void ShowMaterialContextMenu()
    {
        _activeMenu?.DismissImmediately();
        Win32Interop.GetCursorPos(out var cursorPt);

        Action? editLatestAction = CanEditLatestProvider?.Invoke() == true
            ? () => EditLatestRequested?.Invoke(this, EventArgs.Empty)
            : null;

        var menu = new TrayMenuWindow(
            cursorPt,
            _hotkeyDisplay,
            () => CaptureRequested?.Invoke(this, EventArgs.Empty),
            () => OpenMainWindowRequested?.Invoke(this, EventArgs.Empty),
            () => ExitRequested?.Invoke(this, EventArgs.Empty),
            editLatestAction);

        menu.Closed += (_, _) =>
        {
            if (ReferenceEquals(_activeMenu, menu))
            {
                _activeMenu = null;
            }
        };

        _activeMenu = menu;
        menu.Show();
    }

    public void UpdateHotkeyLabel(string hotkeyDisplay)
    {
        if (_disposed) return;
        _hotkeyDisplay = hotkeyDisplay;
        string tooltip = $"Snip · 快捷键 {hotkeyDisplay}";
        _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
    }

    public void RefreshIcon()
    {
        if (_disposed) return;
        var nextIcon = M3BrandIcon.CreateAppTrayIcon();
        var previousIcon = _currentIcon;
        _currentIcon = nextIcon;
        _notifyIcon.Icon = nextIcon;
        previousIcon?.Dispose();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _activeMenu?.DismissImmediately();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _currentIcon?.Dispose();
    }
}
