using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using SnapM3.Models;
using SnapM3.Native;
using SnapM3.Services;
using SnapM3.Theme;
using SnapM3.Views;

namespace SnapM3;

public partial class App : Application
{
    private const string MutexName = @"Local\SnapM3_SingleInstance_Mutex";
    private const string WakeEventName = @"Local\SnapM3_ActivateMainWindow_Event";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _wakeEvent;
    private CancellationTokenSource? _wakeListenerCts;

    private SettingsService? _settingsService;
    private AppSettings _settings = new();
    private GlobalHotkeyService? _hotkeyService;
    private ScreenCaptureService? _screenCaptureService;
    private ClipboardService? _clipboardService;
    private CaptureCoordinator? _captureCoordinator;
    private TrayIconService? _trayService;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Single-instance guard: bring existing running instance to front instead of duplicating
        _instanceMutex = new Mutex(initiallyOwned: true, MutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            try
            {
                using var existingWake = EventWaitHandle.OpenExisting(WakeEventName);
                existingWake.Set();
            }
            catch
            {
                // Best-effort wake signal
            }

            Shutdown(0);
            return;
        }

        StartWakeListener();

        _settingsService = new SettingsService();
        _settings = _settingsService.Load();

        // Apply Material Design 3 theme immediately before creating any visual windows
        ThemeManager.ApplyTheme(_settings.ThemeMode, ColorSeedPreset.OceanBlue);
        SystemEvents.UserPreferenceChanged += OnSystemUserPreferenceChanged;

        _screenCaptureService = new ScreenCaptureService();
        _clipboardService = new ClipboardService();
        _hotkeyService = new GlobalHotkeyService();
        _trayService = new TrayIconService();

        _captureCoordinator = new CaptureCoordinator(
            _screenCaptureService,
            _clipboardService,
            () => _settings,
            () => _mainWindow);

        _mainWindow = new MainWindow(
            _settings,
            _settingsService,
            _hotkeyService,
            _captureCoordinator,
            _trayService);

        MainWindow = _mainWindow;

        // Wire global hotkey trigger
        _hotkeyService.HotkeyTriggered += async (_, _) =>
        {
            await _captureCoordinator.StartCaptureAsync(initiatedFromMainWindow: false);
        };

        // Wire system tray actions
        _trayService.CaptureRequested += async (_, _) =>
        {
            await _captureCoordinator.StartCaptureAsync(initiatedFromMainWindow: false);
        };
        _trayService.OpenMainWindowRequested += (_, _) => _mainWindow.RestoreFromTray();
        _trayService.ExitRequested += (_, _) => ExitApplication();

        // Register persisted global hotkey
        bool registered = _hotkeyService.TryRegister(_settings.CaptureHotkey, out string? error);
        _trayService.UpdateHotkeyLabel(_settings.CaptureHotkey.ToDisplayString());
        _mainWindow.RefreshHotkeyStatus(registered, error);

        bool startInTray = e.Args.Any(arg =>
            string.Equals(arg, "--tray", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(arg, "/tray", StringComparison.OrdinalIgnoreCase));

        if (!startInTray)
        {
            _mainWindow.Show();
        }
    }

    private void StartWakeListener()
    {
        _wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WakeEventName);
        _wakeListenerCts = new CancellationTokenSource();
        var token = _wakeListenerCts.Token;

        Task.Run(() =>
        {
            var handles = new WaitHandle[] { _wakeEvent, token.WaitHandle };
            while (!token.IsCancellationRequested)
            {
                int index = WaitHandle.WaitAny(handles);
                if (index == 0)
                {
                    Dispatcher.BeginInvoke(() => _mainWindow?.RestoreFromTray());
                }
                else
                {
                    break;
                }
            }
        }, token);
    }

    private void OnSystemUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_settings.ThemeMode == AppThemeMode.System)
                {
                    ThemeManager.ApplyTheme(_settings.ThemeMode, ColorSeedPreset.OceanBlue);
                }
                else
                {
                    _trayService?.RefreshIcon();
                }
            });
        }
    }

    private void ExitApplication()
    {
        _mainWindow?.ForceCloseApplication();
        Shutdown(0);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnSystemUserPreferenceChanged;

        _wakeListenerCts?.Cancel();
        _wakeListenerCts?.Dispose();
        _wakeEvent?.Dispose();

        _hotkeyService?.Dispose();
        _trayService?.Dispose();
        _instanceMutex?.Dispose();

        base.OnExit(e);
    }
}
