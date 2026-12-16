using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Snip.Models;
using Snip.Native;
using Snip.Services;
using Snip.Theme;

namespace Snip.Views;

public partial class MainWindow : Window
{
    private readonly AppSettings _settings;
    private readonly SettingsService _settingsService;
    private readonly GlobalHotkeyService _hotkeyService;
    private readonly CaptureCoordinator _captureCoordinator;
    private readonly TrayIconService _trayService;
    private readonly DispatcherTimer _snackbarTimer;

    private bool _isInitializing = true;
    private bool _forceExit;
    private UniformGrid? _historyGrid;

    public MainWindow(
        AppSettings settings,
        SettingsService settingsService,
        GlobalHotkeyService hotkeyService,
        CaptureCoordinator captureCoordinator,
        TrayIconService trayService)
    {
        InitializeComponent();

        _settings = settings;
        _settingsService = settingsService;
        _hotkeyService = hotkeyService;
        _captureCoordinator = captureCoordinator;
        _trayService = trayService;

        _snackbarTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2600) };
        _snackbarTimer.Tick += (_, _) =>
        {
            _snackbarTimer.Stop();
            SnackbarBanner.Visibility = Visibility.Collapsed;
        };

        HistoryItemsControl.ItemsSource = _captureCoordinator.RecentCaptures;
        _captureCoordinator.RecentCaptures.CollectionChanged += OnRecentCapturesChanged;
        _captureCoordinator.StatusMessageRaised += (_, msg) => Dispatcher.Invoke(() => ShowSnackbar(msg));

        SourceInitialized += (_, _) =>
        {
            ThemeManager.ApplyWindowDwmStyle(this, ThemeManager.IsDarkActive);
            M3BrandIcon.ApplyShellIcons(this);
        };
        Loaded += OnWindowLoaded;
    }

    public void ForceCloseApplication()
    {
        _forceExit = true;
        Close();
    }

    public void RestoreFromTray()
    {
        if (!IsVisible)
            Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    public void RefreshHotkeyStatus(bool registered, string? errorMessage)
    {
        if (registered)
        {
            HotkeyErrorBanner.Visibility = Visibility.Collapsed;
        }
        else
        {
            HotkeyErrorText.Text = errorMessage ?? "快捷键已被其他程序占用，请更换组合。";
            HotkeyErrorBanner.Visibility = Visibility.Visible;
        }
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        M3BrandIcon.ApplyShellIcons(this);
        Dispatcher.BeginInvoke(() => M3BrandIcon.ApplyShellIcons(this), DispatcherPriority.ApplicationIdle);
        _isInitializing = true;

        HotkeyRecorder.CurrentBinding = _settings.CaptureHotkey;
        ColorPickRecorder.CurrentBinding = _settings.ColorPickHotkey;

        ThemeSystemRadio.IsChecked = _settings.ThemeMode == AppThemeMode.System;
        ThemeLightRadio.IsChecked = _settings.ThemeMode == AppThemeMode.Light;
        ThemeDarkRadio.IsChecked = _settings.ThemeMode == AppThemeMode.Dark;

        SwitchShowToast.IsChecked = _settings.ShowToastOnCopy;
        SwitchShowMagnifier.IsChecked = _settings.ShowMagnifier;
        SwitchAutoDetectWindows.IsChecked = _settings.AutoDetectWindows;
        SwitchIncludeCursor.IsChecked = _settings.IncludeCursor;
        SwitchHideMainWindow.IsChecked = _settings.HideMainWindowOnCapture;
        SwitchAutoSave.IsChecked = _settings.AutoSaveToFolder;
        SwitchMinimizeToTray.IsChecked = _settings.MinimizeToTrayOnClose;
        SwitchStartWithWindows.IsChecked = _settingsService.IsStartWithWindowsEnabled();

        AutoSaveFolderText.Text = _settings.AutoSaveFolder;
        AutoSaveFolderRow.Opacity = _settings.AutoSaveToFolder ? 1.0 : 0.55;

        UpdateHistoryVisibility();

        _isInitializing = false;
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_forceExit && _settings.MinimizeToTrayOnClose)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        if (!_forceExit)
        {
            Application.Current?.Shutdown(0);
        }
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeRestoreClick(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        bool isMaximized = WindowState == WindowState.Maximized;
        RootWindowBorder.Padding = isMaximized ? new Thickness(7) : new Thickness(0);
        RootWindowBorder.BorderThickness = isMaximized ? new Thickness(0) : new Thickness(1);
        MaximizeRestoreIcon.Data = (Geometry)FindResource(isMaximized ? "IconRestore" : "IconMaximize");
        MaximizeRestoreButton.ToolTip = isMaximized ? "向下还原" : "最大化";
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private async void OnCaptureNowClick(object sender, RoutedEventArgs e)
    {
        await _captureCoordinator.StartCaptureAsync(initiatedFromMainWindow: true);
    }

    private void OnNavChanged(object sender, RoutedEventArgs e)
    {
        if (HomePage is null || AppearancePage is null || SettingsPage is null || AboutPage is null) return;

        HomePage.Visibility = NavHome.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        AppearancePage.Visibility = NavAppearance.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = NavSettings.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        AboutPage.Visibility = NavAbout.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnOpenGitHubClick(object sender, RoutedEventArgs e)
    {
        OpenGitHubRepo();
    }

    private void OnGitHubUrlClick(object sender, MouseButtonEventArgs e)
    {
        OpenGitHubRepo();
    }

    private void OpenGitHubRepo()
    {
        const string repoUrl = "https://github.com/arlo-rin/Snip";
        try
        {
            Process.Start(new ProcessStartInfo(repoUrl) { UseShellExecute = true });
        }
        catch
        {
            ShowSnackbar("无法打开浏览器，请手动访问 GitHub 仓库");
        }
    }

    private void OnHotkeyRecordingStateChanged(object? sender, bool isRecording)
    {
        if (isRecording)
        {
            _hotkeyService.Pause();
        }
        else
        {
            bool ok = _hotkeyService.Resume(out string? err);
            RefreshHotkeyStatus(ok, err);
        }
    }

    private void OnHotkeyCommitted(object? sender, HotkeyBinding newBinding)
    {
        ApplyNewHotkey(newBinding);
    }

    private void OnColorPickHotkeyCommitted(object? sender, HotkeyBinding newBinding)
    {
        _settings.ColorPickHotkey = newBinding.Clone();
        ColorPickRecorder.CurrentBinding = newBinding;
        _settingsService.Save(_settings);
        ShowSnackbar($"截图取色按键已更新为 {newBinding.ToDisplayString()}");
    }

    private void ApplyNewHotkey(HotkeyBinding newBinding)
    {
        _settings.CaptureHotkey = newBinding.Clone();
        HotkeyRecorder.CurrentBinding = newBinding;
        _settingsService.Save(_settings);

        bool ok = _hotkeyService.TryRegister(newBinding, out string? error);
        RefreshHotkeyStatus(ok, error);
        _trayService.UpdateHotkeyLabel(newBinding.ToDisplayString());

        ShowSnackbar(ok
            ? $"全局快捷键已更新为 {newBinding.ToDisplayString()}"
            : error ?? "快捷键注册失败");
    }

    private void OnThemeModeRadioChecked(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        if (ThemeSystemRadio.IsChecked == true) _settings.ThemeMode = AppThemeMode.System;
        else if (ThemeLightRadio.IsChecked == true) _settings.ThemeMode = AppThemeMode.Light;
        else if (ThemeDarkRadio.IsChecked == true) _settings.ThemeMode = AppThemeMode.Dark;

        _settings.ColorSeed = ColorSeedPreset.Antigravity;
        ThemeManager.ApplyTheme(_settings.ThemeMode, ColorSeedPreset.Antigravity);
        _settingsService.Save(_settings);
    }

    private void OnSettingSwitchChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        _settings.ShowToastOnCopy = SwitchShowToast.IsChecked == true;
        _settings.ShowMagnifier = SwitchShowMagnifier.IsChecked == true;
        _settings.AutoDetectWindows = SwitchAutoDetectWindows.IsChecked == true;
        _settings.IncludeCursor = SwitchIncludeCursor.IsChecked == true;
        _settings.HideMainWindowOnCapture = SwitchHideMainWindow.IsChecked == true;
        _settings.AutoSaveToFolder = SwitchAutoSave.IsChecked == true;
        _settings.MinimizeToTrayOnClose = SwitchMinimizeToTray.IsChecked == true;

        AutoSaveFolderRow.Opacity = _settings.AutoSaveToFolder ? 1.0 : 0.55;
        _settingsService.Save(_settings);
    }

    private void OnStartWithWindowsChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        bool enable = SwitchStartWithWindows.IsChecked == true;
        bool ok = _settingsService.TrySetStartWithWindows(enable);
        if (ok)
        {
            _settings.StartWithWindows = enable;
            _settingsService.Save(_settings);
            ShowSnackbar(enable ? "已开启开机自动启动" : "已关闭开机自动启动");
        }
        else
        {
            _isInitializing = true;
            SwitchStartWithWindows.IsChecked = !enable;
            _isInitializing = false;
            ShowSnackbar("无法修改开机启动项，请检查系统权限");
        }
    }

    private void OnAutoSavePathClick(object sender, MouseButtonEventArgs e)
    {
        OnBrowseAutoSaveFolderClick(sender, e);
    }

    private void OnBrowseAutoSaveFolderClick(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "选择截图自动保存目录",
            UseDescriptionForTitle = true,
            SelectedPath = Directory.Exists(_settings.AutoSaveFolder)
                ? _settings.AutoSaveFolder
                : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK &&
            !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            _settings.AutoSaveFolder = dialog.SelectedPath;
            AutoSaveFolderText.Text = _settings.AutoSaveFolder;
            _settingsService.Save(_settings);
            ShowSnackbar("已更新自动保存目录");
        }
    }

    private void OnRecentCapturesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        UpdateHistoryVisibility();
    }

    private void UpdateHistoryVisibility()
    {
        int count = _captureCoordinator.RecentCaptures.Count;
        HistoryCountText.Text = count.ToString();
        bool hasItems = count > 0;
        HistoryCountBadge.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
        EmptyHistoryState.Visibility = hasItems ? Visibility.Collapsed : Visibility.Visible;
        HistoryCard.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
        ClearHistoryButton.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
        UpdateHistoryGridColumns();
    }

    private void OnHistoryUniformGridLoaded(object sender, RoutedEventArgs e)
    {
        _historyGrid = sender as UniformGrid;
        UpdateHistoryGridColumns();
    }

    private void OnHistoryItemsSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateHistoryGridColumns();
    }

    private void UpdateHistoryGridColumns()
    {
        if (_historyGrid is null) return;
        double width = HistoryItemsControl.ActualWidth;
        if (width <= 0) return;

        int count = _captureCoordinator.RecentCaptures.Count;
        int fitCols = Math.Max(2, (int)Math.Floor(width / 256.0));
        int cols = count >= 2 ? Math.Clamp(fitCols, 2, Math.Min(4, count)) : 2;
        if (_historyGrid.Columns != cols)
            _historyGrid.Columns = cols;
    }

    private void OnHistoryCopyClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: CaptureRecord record })
        {
            _captureCoordinator.CopyRecordToClipboard(record);
        }
    }

    private void OnHistorySaveClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: CaptureRecord record })
        {
            _captureCoordinator.SaveCaptureWithDialog(record);
        }
    }

    private void OnClearHistoryClick(object sender, RoutedEventArgs e)
    {
        _captureCoordinator.ClearHistory();
        ShowSnackbar("已清空全部截图记录");
    }

    private void OnHistoryThumbnailClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: CaptureRecord record })
        {
            _captureCoordinator.OpenEditorForRecord(record, openOcrOnLoad: false);
            e.Handled = true;
        }
    }

    private void OnHistoryThumbnailRightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: CaptureRecord record })
        {
            _captureCoordinator.OpenEditorForRecord(record, openOcrOnLoad: false);
            e.Handled = true;
        }
    }

    private void OnWorkspaceViewportSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is FrameworkElement el && el.ActualWidth > 0 && el.ActualHeight > 0)
        {
            var clip = new RectangleGeometry(new Rect(0, 0, el.ActualWidth, el.ActualHeight), 13.0, 13.0);
            clip.Freeze();
            el.Clip = clip;
        }
    }

    private void OnHistoryThumbnailImageSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is FrameworkElement img && img.ActualWidth > 0 && img.ActualHeight > 0)
        {
            double r = Math.Min(8.0, Math.Min(img.ActualWidth, img.ActualHeight) * 0.35);
            var clip = new RectangleGeometry(new Rect(0, 0, img.ActualWidth, img.ActualHeight), r, r);
            clip.Freeze();
            img.Clip = clip;
        }
    }

    public void ShowSnackbar(string message)
    {
        SnackbarText.Text = message;
        SnackbarBanner.Visibility = Visibility.Visible;
        _snackbarTimer.Stop();
        _snackbarTimer.Start();
    }
}
