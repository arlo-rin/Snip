using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using Snip.Models;
using Snip.Native;
using Snip.Services;
using Snip.Theme;
using Snip.Views;

namespace Snip;

public partial class App : Application
{
    private const string MutexName = @"Local\Snip_SingleInstance_Mutex";
    private const string WakeEventName = @"Local\Snip_ActivateMainWindow_Event";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _wakeEvent;
    private CancellationTokenSource? _wakeListenerCts;

    private SettingsService? _settingsService;
    private AppSettings _settings = new();
    private GlobalHotkeyService? _hotkeyService;
    private ScreenCaptureService? _screenCaptureService;
    private ClipboardService? _clipboardService;
    private OcrService? _ocrService;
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

        // Apply Antigravity theme immediately before creating any visual windows
        ThemeManager.ApplyTheme(_settings.ThemeMode, ColorSeedPreset.Antigravity);
        SystemEvents.UserPreferenceChanged += OnSystemUserPreferenceChanged;

        _screenCaptureService = new ScreenCaptureService();
        _clipboardService = new ClipboardService();
        _ocrService = new OcrService();
        _hotkeyService = new GlobalHotkeyService();
        _trayService = new TrayIconService();

        _captureCoordinator = new CaptureCoordinator(
            _screenCaptureService,
            _clipboardService,
            () => _settings,
            () => _mainWindow,
            _ocrService);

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
        _trayService.CanEditLatestProvider = () => _captureCoordinator.HasRecentCaptures;
        _trayService.CaptureRequested += async (_, _) =>
        {
            await _captureCoordinator.StartCaptureAsync(initiatedFromMainWindow: false);
        };
        _trayService.EditLatestRequested += (_, _) => _captureCoordinator.OpenLatestCaptureEditor();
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
                    ThemeManager.ApplyTheme(_settings.ThemeMode, ColorSeedPreset.Antigravity);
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
