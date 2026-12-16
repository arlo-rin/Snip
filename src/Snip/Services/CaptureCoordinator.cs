using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Snip.Models;
using Snip.Views;

namespace Snip.Services;

public sealed class CaptureCoordinator
{
    private const int MaxHistoryCount = 12;

    private readonly ScreenCaptureService _screenCapture;
    private readonly ClipboardService _clipboard;
    private readonly OcrService _ocrService;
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
        Func<Window?> mainWindowAccessor,
        OcrService? ocrService = null)
    {
        _screenCapture = screenCapture;
        _clipboard = clipboard;
        _settingsAccessor = settingsAccessor;
        _mainWindowAccessor = mainWindowAccessor;
        _ocrService = ocrService ?? new OcrService();
    }

    public async Task StartCaptureAsync(bool initiatedFromMainWindow = false)
    {
        if (_isCapturing) return;
        _isCapturing = true;

        var settings = _settingsAccessor();
        var mainWindow = _mainWindowAccessor();
        bool temporarilyHidMainWindow = false;
        ImageEditorWindow? openedEditor = null;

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

            if ((overlay.Outcome is CaptureOverlayOutcome.RegionSelected or CaptureOverlayOutcome.EditRegionSelected) &&
                !overlay.SelectedPhysicalRect.IsEmpty)
            {
                var cropped = _screenCapture.CropRegion(desktop, overlay.SelectedPhysicalRect);

                if (overlay.Outcome == CaptureOverlayOutcome.EditRegionSelected)
                {
                    openedEditor = OpenEditorInternal(cropped, existingRecord: null, openOcrOnLoad: false);
                }
                else
                {
                    FinalizeCapturedImage(cropped, existingRecord: null, showToastNotification: true, alreadyCopiedToClipboard: false);
                }
            }
            else if (overlay.Outcome == CaptureOverlayOutcome.ColorPicked && !string.IsNullOrWhiteSpace(overlay.PickedHexColor))
            {
                _clipboard.TryCopyText(overlay.PickedHexColor);
                StatusMessageRaised?.Invoke(this, $"已复制色值 {overlay.PickedHexColor}");

                if (settings.ShowToastOnCopy)
                {
                    Color swatch = (Color)ColorConverter.ConvertFromString(overlay.PickedHexColor);
                    ShowToast($"已复制色值 {overlay.PickedHexColor}", colorSwatch: swatch);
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
                if (initiatedFromMainWindow && openedEditor is null)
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

            if (openedEditor is not null)
            {
                openedEditor.Activate();
                openedEditor.Focus();
            }

            _isCapturing = false;
        }
    }

    public bool HasRecentCaptures => RecentCaptures.Count > 0;

    public void OpenLatestCaptureEditor()
    {
        if (RecentCaptures.Count > 0)
        {
            OpenEditorForRecord(RecentCaptures[0], openOcrOnLoad: false);
        }
    }

    public void OpenEditorForRecord(CaptureRecord record, bool openOcrOnLoad = false)
    {
        DismissActiveToast();
        var editor = OpenEditorInternal(record.Image, record, openOcrOnLoad);
        editor.Activate();
    }

    private ImageEditorWindow OpenEditorInternal(BitmapSource image, CaptureRecord? existingRecord, bool openOcrOnLoad)
    {
        var editor = new ImageEditorWindow(
            image,
            _ocrService,
            _clipboard,
            _screenCapture,
            existingRecord,
            onImageExported: (rendered, sessionRec, showToast) =>
                FinalizeCapturedImage(rendered, sessionRec, showToast, alreadyCopiedToClipboard: true),
            onImageSavedToFile: (rendered, sessionRec, filePath) =>
                RecordSavedImage(rendered, sessionRec, filePath),
            openOcrOnLoad: openOcrOnLoad);

        editor.Show();
        return editor;
    }

    private CaptureRecord RecordSavedImage(BitmapSource image, CaptureRecord? existingRecord, string filePath)
    {
        CaptureRecord record;
        if (existingRecord is null)
        {
            record = new CaptureRecord
            {
                Image = image,
                CapturedAt = DateTime.Now,
                SavedFilePath = filePath
            };
            AddHistoryRecord(record);
        }
        else
        {
            existingRecord.Image = image;
            existingRecord.SavedFilePath = filePath;
            record = existingRecord;
        }

        CaptureCompleted?.Invoke(this, record);
        StatusMessageRaised?.Invoke(this, $"已保存至 {filePath}");
        return record;
    }

    private CaptureRecord FinalizeCapturedImage(
        BitmapSource image,
        CaptureRecord? existingRecord,
        bool showToastNotification,
        bool alreadyCopiedToClipboard)
    {
        var settings = _settingsAccessor();
        bool copied = alreadyCopiedToClipboard;
        string? copyError = null;

        if (!copied)
        {
            copied = _clipboard.TryCopyImage(image, out copyError);
        }

        CaptureRecord record;
        if (existingRecord is null)
        {
            record = new CaptureRecord
            {
                Image = image,
                CapturedAt = DateTime.Now
            };
            AddHistoryRecord(record);
        }
        else
        {
            existingRecord.Image = image;
            record = existingRecord;
        }

        if (settings.AutoSaveToFolder)
        {
            try
            {
                string fileName = $"Snip_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png";
                string fullPath = Path.Combine(settings.AutoSaveFolder, fileName);
                _screenCapture.SaveAsPng(image, fullPath);
                record.SavedFilePath = fullPath;
            }
            catch
            {
                // Non-fatal auto-save failure; clipboard still succeeded
            }
        }

        CaptureCompleted?.Invoke(this, record);

        if (copied)
        {
            // The corner toast is the confirmation. Skip the main-window banner so the two don't stack.
            if (showToastNotification && settings.ShowToastOnCopy)
                ShowToast("已复制到剪贴板");
            else
                StatusMessageRaised?.Invoke(this, $"已复制截图 ({record.DimensionsText} px)");
        }
        else
        {
            StatusMessageRaised?.Invoke(this, copyError ?? "写入剪贴板失败");
            ShowToast("复制失败");
        }

        return record;
    }

    public bool CopyRecordToClipboard(CaptureRecord record)
    {
        bool ok = _clipboard.TryCopyImage(record.Image, out string? error);
        if (ok)
        {
            StatusMessageRaised?.Invoke(this, $"已重新复制截图 ({record.DimensionsText} px)");
            if (_settingsAccessor().ShowToastOnCopy)
            {
                ShowToast("已复制到剪贴板");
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
        Color? colorSwatch = null)
    {
        DismissActiveToast();
        var toast = new ToastNotificationWindow(title, colorSwatch: colorSwatch);
        toast.Closed += (_, _) =>
        {
            if (ReferenceEquals(_activeToast, toast))
                _activeToast = null;
        };
        _activeToast = toast;
        toast.Show();
    }
}
