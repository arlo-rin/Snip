using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using SnapM3.Models;
using SnapM3.Views;

namespace SnapM3.Services;

public sealed class CaptureCoordinator
{
    private const int MaxHistoryCount = 12;

    private readonly ScreenCaptureService _screenCapture;
    private readonly ClipboardService _clipboard;
    private readonly Func<AppSettings> _settingsAccessor;
    private readonly Func<Window?> _mainWindowAccessor;

    private bool _isCapturing;
    private ToastNotificationWindow? _activeToast;

    public ObservableCollection<CaptureRecord> RecentCaptures { get; } = new();

    public event EventHandler<CaptureRecord>? CaptureCompleted;
    public event EventHandler<string>? StatusMessageRaised;

    public CaptureCoordinator(
        ScreenCaptureService screenCapture,
        ClipboardService clipboard,
        Func<AppSettings> settingsAccessor,
        Func<Window?> mainWindowAccessor)
    {
        _screenCapture = screenCapture;
        _clipboard = clipboard;
        _settingsAccessor = settingsAccessor;
        _mainWindowAccessor = mainWindowAccessor;
    }

    public async Task StartCaptureAsync(bool initiatedFromMainWindow = false)
    {
        if (_isCapturing) return;
        _isCapturing = true;

        var settings = _settingsAccessor();
        var mainWindow = _mainWindowAccessor();
        bool temporarilyHidMainWindow = false;

        try
        {
            // Close any existing toast so it won't appear inside the new screenshot
            DismissActiveToast();

            if (settings.HideMainWindowOnCapture &&
                mainWindow is not null &&
                mainWindow.IsVisible &&
                mainWindow.WindowState != WindowState.Minimized)
            {
                mainWindow.Hide();
                temporarilyHidMainWindow = true;
                await Task.Delay(150);
            }

            CapturedDesktop desktop = _screenCapture.CaptureVirtualDesktop(settings.IncludeCursor);

            var overlay = new CaptureOverlayWindow(
                desktop,
                settings.ShowMagnifier,
                settings.AutoDetectWindows,
                settings.ColorPickHotkey);
            overlay.ShowDialog();

            if (overlay.Outcome == CaptureOverlayOutcome.RegionSelected && !overlay.SelectedPhysicalRect.IsEmpty)
            {
                var cropped = _screenCapture.CropRegion(desktop, overlay.SelectedPhysicalRect);
                bool copied = _clipboard.TryCopyImage(cropped, out string? copyError);

                var record = new CaptureRecord
                {
                    Image = cropped,
                    CapturedAt = DateTime.Now
                };

                if (settings.AutoSaveToFolder)
                {
                    try
                    {
                        string fileName = $"Snip_{record.CapturedAt:yyyyMMdd_HHmmss_fff}.png";
                        string fullPath = Path.Combine(settings.AutoSaveFolder, fileName);
                        _screenCapture.SaveAsPng(cropped, fullPath);
                        record.SavedFilePath = fullPath;
                    }
                    catch
                    {
                        // Non-fatal auto-save failure; clipboard still succeeded
                    }
                }

                AddHistoryRecord(record);
                CaptureCompleted?.Invoke(this, record);

                if (copied)
                {
                    string subtitle = record.SavedFilePath is not null
                        ? $"{record.DimensionsText} px · 已粘贴板复制并自动保存"
                        : $"{record.DimensionsText} px · 直接按 Ctrl+V 粘贴";

                    StatusMessageRaised?.Invoke(this, $"已复制截图 ({record.DimensionsText} px)");

                    if (settings.ShowToastOnCopy)
                    {
                        ShowToast(
                            "已复制到剪贴板",
                            subtitle,
                            thumbnail: cropped,
                            onSaveClicked: () => SaveCaptureWithDialog(record));
                    }
                }
                else
                {
                    StatusMessageRaised?.Invoke(this, copyError ?? "写入剪贴板失败");
                    ShowToast("复制失败", copyError ?? "请重试", thumbnail: cropped);
                }
            }
            else if (overlay.Outcome == CaptureOverlayOutcome.ColorPicked && !string.IsNullOrWhiteSpace(overlay.PickedHexColor))
            {
                _clipboard.TryCopyText(overlay.PickedHexColor);
                StatusMessageRaised?.Invoke(this, $"已复制色值 {overlay.PickedHexColor}");

                if (settings.ShowToastOnCopy)
                {
                    Color swatch = (Color)ColorConverter.ConvertFromString(overlay.PickedHexColor);
                    ShowToast(
                        $"已复制色值 {overlay.PickedHexColor}",
                        $"RGB({swatch.R}, {swatch.G}, {swatch.B}) · 按 Ctrl+V 粘贴 HEX",
                        colorSwatch: swatch);
                }
            }
        }
        catch (Exception ex)
        {
            StatusMessageRaised?.Invoke(this, $"截图出错: {ex.Message}");
        }
        finally
        {
            if (temporarilyHidMainWindow && mainWindow is not null)
            {
                if (initiatedFromMainWindow)
                {
                    mainWindow.Show();
                }
                else
                {
                    mainWindow.ShowActivated = false;
                    mainWindow.Show();
                    mainWindow.ShowActivated = true;
                }
            }

            _isCapturing = false;
        }
    }

    public bool CopyRecordToClipboard(CaptureRecord record)
    {
        bool ok = _clipboard.TryCopyImage(record.Image, out string? error);
        if (ok)
        {
            StatusMessageRaised?.Invoke(this, $"已重新复制截图 ({record.DimensionsText} px)");
            if (_settingsAccessor().ShowToastOnCopy)
            {
                ShowToast(
                    "已重新复制到剪贴板",
                    $"{record.DimensionsText} px · 直接按 Ctrl+V 粘贴",
                    thumbnail: record.Image,
                    onSaveClicked: () => SaveCaptureWithDialog(record));
            }
        }
        else
        {
            StatusMessageRaised?.Invoke(this, error ?? "复制失败");
        }

        return ok;
    }

    public void SaveCaptureWithDialog(CaptureRecord record)
    {
        var dialog = new SaveFileDialog
        {
            Title = "保存截图为 PNG",
            Filter = "PNG 图片 (*.png)|*.png",
            FileName = $"Snip_{record.CapturedAt:yyyyMMdd_HHmmss}.png",
            DefaultExt = ".png"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                _screenCapture.SaveAsPng(record.Image, dialog.FileName);
                record.SavedFilePath = dialog.FileName;
                StatusMessageRaised?.Invoke(this, $"已保存至 {dialog.FileName}");
            }
            catch (Exception ex)
            {
                StatusMessageRaised?.Invoke(this, $"保存失败: {ex.Message}");
            }
        }
    }

    public void ClearHistory()
    {
        RecentCaptures.Clear();
    }

    private void AddHistoryRecord(CaptureRecord record)
    {
        RecentCaptures.Insert(0, record);
        while (RecentCaptures.Count > MaxHistoryCount)
        {
            RecentCaptures.RemoveAt(RecentCaptures.Count - 1);
        }
    }

    private void DismissActiveToast()
    {
        if (_activeToast is not null)
        {
            try { _activeToast.Close(); } catch { }
            _activeToast = null;
        }
    }

    private void ShowToast(
        string title,
        string subtitle,
        System.Windows.Media.Imaging.BitmapSource? thumbnail = null,
        Color? colorSwatch = null,
        Action? onSaveClicked = null)
    {
        DismissActiveToast();
        var toast = new ToastNotificationWindow(title, subtitle, thumbnail, colorSwatch, onSaveClicked);
        toast.Closed += (_, _) =>
        {
            if (ReferenceEquals(_activeToast, toast))
                _activeToast = null;
        };
        _activeToast = toast;
        toast.Show();
    }
}
