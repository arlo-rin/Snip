using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Snip.Controls;
using Snip.Models;
using Snip.Native;
using Snip.Services;
using Snip.Theme;

namespace Snip.Views;

public partial class ImageEditorWindow : Window
{
    private sealed record EditorSnapshot(BitmapSource BaseImage, List<AnnotationItem> Annotations);

    private enum ToolOptionSlot { Rect, Circle, Brush, Arrow, Text }

    private sealed class ToolStyleState
    {
        public Color Color { get; set; } = Color.FromRgb(0xEF, 0x44, 0x44);
        public double Thickness { get; set; } = 4.0;
    }

    private static readonly Dictionary<ToolOptionSlot, ToolStyleState> _toolStyles = new()
    {
        [ToolOptionSlot.Rect] = new(),
        [ToolOptionSlot.Circle] = new(),
        [ToolOptionSlot.Brush] = new(),
        [ToolOptionSlot.Arrow] = new(),
        [ToolOptionSlot.Text] = new()
    };

    private readonly ImageRenderService _renderService = new();
    private readonly OcrService _ocrService;
    private readonly ClipboardService _clipboardService;
    private readonly ScreenCaptureService _screenCaptureService;
    private readonly Func<BitmapSource, CaptureRecord?, bool, CaptureRecord?>? _onImageExported;
    private readonly Func<BitmapSource, CaptureRecord?, string, CaptureRecord?>? _onImageSavedToFile;
    private readonly bool _openOcrOnLoad;

    private readonly List<AnnotationItem> _annotations = new();
    private readonly Stack<EditorSnapshot> _undoStack = new();
    private readonly Stack<EditorSnapshot> _redoStack = new();
    private readonly DispatcherTimer _snackbarTimer;

    private BitmapSource _baseImage;
    private CaptureRecord? _sessionRecord;

    private EditorTool _currentTool = EditorTool.Brush;
    private AnnotationShapeKind _activeShapeKind = AnnotationShapeKind.Rectangle;
    private CropAspectPreset _activeCropAspect = CropAspectPreset.Free;

    private ToolOptionSlot? _popoverTargetSlot;
    private UIElement? _popoverAnchorButton;

    // Inline text active style (isolated from other tools)
    private Color _inlineColor = Color.FromRgb(0xEF, 0x44, 0x44);
    private double _inlineFontSize = 22.0;
    private bool _inlineTextBold = true;
    private TextBackdropMode _inlineBackdropMode = TextBackdropMode.Pill;

    private double _zoom = 1.0;
    private bool _isSyncingUi = true;
    private bool _forceClose;

    // Active drag / drawing state
    private bool _isDragging;
    private Point _dragStartImg;
    private Point _dragLastImg;
    private AnnotationItem? _activeDraft;
    private AnnotationItem? _selectedAnnotation;

    // Selection manipulation state
    private enum SelectionDragMode { None, Move, ResizeBounds, ArrowStart, ArrowEnd }
    private SelectionDragMode _selectionDragMode = SelectionDragMode.None;
    private CropHandle _selectionResizeHandle = CropHandle.None;
    private Rect _selectionStartBounds = Rect.Empty;
    private EditorSnapshot? _selectionDragInitialSnapshot;
    private bool _selectionDidMutate;

    // Secondary crop drag state
    private Rect _cropRect = Rect.Empty;
    private Rect _cropDragStartRect = Rect.Empty;
    private CropHandle _activeCropHandle = CropHandle.None;
    private bool _isDrawingNewCrop;

    // Inline text editing state
    private TextAnnotation? _editingTextTarget;
    private Point _inlineTextPosition;

    // Pan state (middle mouse or space + left drag)
    private bool _isPanning;
    private Point _panStartScreen;
    private double _panStartHOffset;
    private double _panStartVOffset;

    // OCR state
    private CancellationTokenSource? _ocrCts;
    private IReadOnlyList<OcrLineInfo> _ocrLines = Array.Empty<OcrLineInfo>();
    private BitmapSource? _lastOcrBaseImage;
    private string? _lastOcrLangTag;
    private int _hoveredOcrIndex = -1;

    public ImageEditorWindow(
        BitmapSource initialImage,
        OcrService ocrService,
        ClipboardService clipboardService,
        ScreenCaptureService screenCaptureService,
        CaptureRecord? sourceRecord = null,
        Func<BitmapSource, CaptureRecord?, bool, CaptureRecord?>? onImageExported = null,
        Func<BitmapSource, CaptureRecord?, string, CaptureRecord?>? onImageSavedToFile = null,
        bool openOcrOnLoad = false)
    {
        InitializeComponent();
        _isSyncingUi = false;

        _ocrService = ocrService;
        _clipboardService = clipboardService;
        _screenCaptureService = screenCaptureService;
        _sessionRecord = sourceRecord;
        _onImageExported = onImageExported;
        _onImageSavedToFile = onImageSavedToFile;
        _openOcrOnLoad = openOcrOnLoad;

        _baseImage = _renderService.NormalizeTo96DpiBgr32(initialImage);

        _snackbarTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2400) };
        _snackbarTimer.Tick += (_, _) =>
        {
            _snackbarTimer.Stop();
            EditorSnackbar.Visibility = Visibility.Collapsed;
        };

        InitializeOcrLanguages();
        PositionWindowOnActiveMonitor();

        ToolOptionsPopover.CustomPopupPlacementCallback = (popupSize, targetSize, _) =>
        {
            double x = (targetSize.Width - popupSize.Width) * 0.5;
            // Account for the 8px top shadow-breathing padding inside ToolOptionsPopover
            double y = targetSize.Height + 2;
            return new[]
            {
                new CustomPopupPlacement(new Point(x, y), PopupPrimaryAxis.Horizontal)
            };
        };

        Deactivated += (_, _) => CloseToolOptionsPopover();
        LocationChanged += (_, _) => CloseToolOptionsPopover();
        SizeChanged += (_, _) => CloseToolOptionsPopover();

        SourceInitialized += (_, _) =>
        {
            ThemeManager.ApplyWindowDwmStyle(this, ThemeManager.IsDarkActive);
            M3BrandIcon.ApplyShellIcons(this);
        };
        ThemeManager.ThemeChanged += OnThemeChanged;
        Loaded += OnWindowLoaded;
        Closed += OnWindowClosed;
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            ThemeManager.ApplyWindowDwmStyle(this, ThemeManager.IsDarkActive);
            CanvasSurface.AccentColor = ThemeManager.CurrentAccentColor;
            CanvasSurface.Refresh();
            UpdateInlineTextVisualStyle();
            UpdateToolPropertyPanels();
        });
    }

    private async void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        M3BrandIcon.ApplyShellIcons(this);
        Dispatcher.BeginInvoke(() => M3BrandIcon.ApplyShellIcons(this), DispatcherPriority.ApplicationIdle);
        CanvasSurface.AccentColor = ThemeManager.CurrentAccentColor;
        ApplyBaseImageToSurface(_baseImage);
        UpdateToolPropertyPanels();
        FitImageOrDefaultZoom();

        if (_openOcrOnLoad)
        {
            SelectTool(EditorTool.Select);
            SetOcrPanelOpen(true);
            await RunOcrAsync();
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
        _ocrCts?.Cancel();
        _ocrCts?.Dispose();
    }

    private void PositionWindowOnActiveMonitor()
    {
        var workArea = Win32Interop.GetMonitorWorkAreaAtCursor();
        // Estimate DPI scale roughly before SourceInitialized using primary screen metrics; refine in Loaded if needed
        double dpiScale = 1.0;
        try
        {
            using var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero);
            dpiScale = Math.Max(1.0, g.DpiX / 96.0);
        }
        catch { }

        double workW = workArea.Width / dpiScale;
        double workH = workArea.Height / dpiScale;
        double workL = workArea.Left / dpiScale;
        double workT = workArea.Top / dpiScale;

        double targetW = Math.Clamp(_baseImage.PixelWidth + 180, 940, Math.Max(860, workW * 0.90));
        double targetH = Math.Clamp(_baseImage.PixelHeight + 170, 620, Math.Max(560, workH * 0.90));

        Width = targetW;
        Height = targetH;
        Left = workL + Math.Max(0, (workW - targetW) * 0.5);
        Top = workT + Math.Max(0, (workH - targetH) * 0.5);
    }

    private void InitializeOcrLanguages()
    {
        var langs = _ocrService.GetAvailableLanguages();
        OcrLanguageCombo.ItemsSource = langs;
        OcrLanguageCombo.SelectedValue = OcrService.AutoLanguageTag;
    }

    private void ApplyBaseImageToSurface(BitmapSource image)
    {
        _baseImage = _renderService.NormalizeTo96DpiBgr32(image);
        BaseImageView.Source = _baseImage;
        EditorSurface.Width = _baseImage.PixelWidth;
        EditorSurface.Height = _baseImage.PixelHeight;
        CanvasSurface.Width = _baseImage.PixelWidth;
        CanvasSurface.Height = _baseImage.PixelHeight;
        InlineTextOverlayCanvas.Width = _baseImage.PixelWidth;
        InlineTextOverlayCanvas.Height = _baseImage.PixelHeight;
        DimensionsBadgeText.Text = $"{_baseImage.PixelWidth} × {_baseImage.PixelHeight} px";
        RefreshSurface();
    }

    private void RefreshSurface()
    {
        IReadOnlyList<AnnotationItem> displayList = _editingTextTarget is null
            ? _annotations
            : _annotations.Where(a => !ReferenceEquals(a, _editingTextTarget)).ToList();

        CanvasSurface.Annotations = displayList;
        CanvasSurface.ActiveDraft = _activeDraft;
        CanvasSurface.SelectedAnnotation = _selectedAnnotation;
        CanvasSurface.Zoom = _zoom;
        CanvasSurface.IsCropping = _currentTool == EditorTool.Crop;
        CanvasSurface.CropRect = _cropRect;
        CanvasSurface.OcrLines = _ocrLines;
        CanvasSurface.ShowOcrHighlights = OcrDrawerPanel.Visibility == Visibility.Visible &&
                                          OcrHighlightToggle.IsChecked == true;
        CanvasSurface.HoveredOcrIndex = _hoveredOcrIndex;
        CanvasSurface.Refresh();

        UpdateHistoryButtons();
        UpdateCropDimensionsDisplay();
    }

    private void UpdateHistoryButtons()
    {
        UndoButton.IsEnabled = _undoStack.Count > 0;
        RedoButton.IsEnabled = _redoStack.Count > 0;
        UpdateDeleteOrClearButton();
    }

    private void UpdateDeleteOrClearButton()
    {
        bool hasSelected = _currentTool == EditorTool.Select && _selectedAnnotation is not null;
        if (hasSelected)
        {
            DeleteOrClearButton.IsEnabled = true;
            DeleteOrClearButton.Foreground = (Brush)FindResource("M3ErrorBrush");
            DeleteOrClearButton.ToolTip = "删除选中标注 (Del)";
        }
        else if (_annotations.Count > 0)
        {
            DeleteOrClearButton.IsEnabled = true;
            DeleteOrClearButton.ClearValue(ForegroundProperty);
            DeleteOrClearButton.ToolTip = "清空全部标注";
        }
        else
        {
            DeleteOrClearButton.IsEnabled = false;
            DeleteOrClearButton.ClearValue(ForegroundProperty);
            DeleteOrClearButton.ToolTip = "删除 / 清空标注";
        }
    }

    private void PushUndoSnapshot()
    {
        _undoStack.Push(new EditorSnapshot(
            _baseImage,
            _annotations.Select(a => a.Clone()).ToList()));
        _redoStack.Clear();
        UpdateHistoryButtons();
    }

    private void PerformUndo()
    {
        CommitInlineText();
        if (_undoStack.Count == 0) return;

        _redoStack.Push(new EditorSnapshot(
            _baseImage,
            _annotations.Select(a => a.Clone()).ToList()));

        var prev = _undoStack.Pop();
        RestoreSnapshot(prev);
        ShowEditorSnackbar("已撤销");
    }

    private void PerformRedo()
    {
        CommitInlineText();
        if (_redoStack.Count == 0) return;

        _undoStack.Push(new EditorSnapshot(
            _baseImage,
            _annotations.Select(a => a.Clone()).ToList()));

        var next = _redoStack.Pop();
        RestoreSnapshot(next);
        ShowEditorSnackbar("已重做");
    }

    private void RestoreSnapshot(EditorSnapshot snap)
    {
        bool sizeChanged = snap.BaseImage.PixelWidth != _baseImage.PixelWidth ||
                           snap.BaseImage.PixelHeight != _baseImage.PixelHeight;

        _annotations.Clear();
        _annotations.AddRange(snap.Annotations.Select(a => a.Clone()));
        _selectedAnnotation = null;
        _activeDraft = null;

        if (!ReferenceEquals(snap.BaseImage, _baseImage))
        {
            ClearOcrCache();
            ApplyBaseImageToSurface(snap.BaseImage);
            if (_currentTool == EditorTool.Crop)
            {
                ResetCropRectToFull();
            }
            if (sizeChanged)
            {
                FitImageOrDefaultZoom();
            }
        }
        else
        {
            RefreshSurface();
        }
    }

    #region Zoom & Viewport

    private void SetZoom(double newZoom)
    {
        _zoom = Math.Clamp(newZoom, 0.15, 6.0);
        CanvasZoomTransform.ScaleX = _zoom;
        CanvasZoomTransform.ScaleY = _zoom;
        ZoomPercentText.Text = $"{Math.Round(_zoom * 100):0}%";

        // NearestNeighbor at high zoom preserves sharp screenshot pixels; HighQuality smooths downscaling
        RenderOptions.SetBitmapScalingMode(
            BaseImageView,
            _zoom >= 2.0 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);

        CanvasSurface.Zoom = _zoom;
        CanvasSurface.Refresh();
    }

    private void FitImageOrDefaultZoom()
    {
        double availW = Math.Max(200, CanvasScrollViewer.ViewportWidth > 0 ? CanvasScrollViewer.ViewportWidth - 64 : Width - 90);
        double availH = Math.Max(200, CanvasScrollViewer.ViewportHeight > 0 ? CanvasScrollViewer.ViewportHeight - 64 : Height - 160);

        if (_baseImage.PixelWidth <= availW && _baseImage.PixelHeight <= availH)
        {
            SetZoom(1.0);
        }
        else
        {
            double fit = Math.Min(availW / _baseImage.PixelWidth, availH / _baseImage.PixelHeight);
            SetZoom(Math.Clamp(fit, 0.15, 1.0));
        }
    }

    private void FitImageToViewport()
    {
        double availW = Math.Max(200, CanvasScrollViewer.ViewportWidth - 64);
        double availH = Math.Max(200, CanvasScrollViewer.ViewportHeight - 64);
        double fit = Math.Min(availW / _baseImage.PixelWidth, availH / _baseImage.PixelHeight);
        SetZoom(Math.Clamp(fit, 0.15, 4.0));
    }

    private void OnZoomInClick(object sender, RoutedEventArgs e) => SetZoom(_zoom * 1.2);
    private void OnZoomOutClick(object sender, RoutedEventArgs e) => SetZoom(_zoom / 1.2);
    private void OnZoomActualClick(object sender, RoutedEventArgs e) => SetZoom(1.0);
    private void OnZoomFitClick(object sender, RoutedEventArgs e) => FitImageToViewport();

    private void OnViewportPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta == 0) return;

        Point mouseInViewport = e.GetPosition(CanvasScrollViewer);
        Point mouseInSurface = e.GetPosition(EditorSurface);

        double factor = e.Delta > 0 ? 1.15 : 1.0 / 1.15;
        SetZoom(_zoom * factor);
        CanvasScrollViewer.UpdateLayout();

        Point newPosInViewport = EditorSurface.TranslatePoint(mouseInSurface, CanvasScrollViewer);
        CanvasScrollViewer.ScrollToHorizontalOffset(CanvasScrollViewer.HorizontalOffset + (newPosInViewport.X - mouseInViewport.X));
        CanvasScrollViewer.ScrollToVerticalOffset(CanvasScrollViewer.VerticalOffset + (newPosInViewport.Y - mouseInViewport.Y));
        e.Handled = true;
    }

    #endregion

    #region Tool & Property Ribbon Handlers

    private void SelectTool(EditorTool tool)
    {
        bool toolChanged = _currentTool != tool;
        CommitInlineText();
        _isDragging = false;
        _activeDraft = null;

        if (tool != EditorTool.Select)
        {
            _selectedAnnotation = null;
        }

        _currentTool = tool;
        bool isCircleKind = _activeShapeKind is AnnotationShapeKind.Circle or AnnotationShapeKind.Ellipse;

        _isSyncingUi = true;
        ToolRectRadio.IsChecked = tool == EditorTool.Shape && !isCircleKind;
        ToolCircleRadio.IsChecked = tool == EditorTool.Shape && isCircleKind;
        ToolBrushRadio.IsChecked = tool == EditorTool.Brush;
        ToolArrowRadio.IsChecked = tool == EditorTool.Arrow;
        ToolTextRadio.IsChecked = tool == EditorTool.Text;
        ToolCropRadio.IsChecked = tool == EditorTool.Crop;
        ToolSelectRadio.IsChecked = tool == EditorTool.Select;
        _isSyncingUi = false;

        if (tool == EditorTool.Crop && toolChanged)
        {
            ResetCropRectToFull();
        }

        UpdateSurfaceCursor();
        UpdateToolPropertyPanels();
        RefreshSurface();
    }

    private void SelectShapeTool(AnnotationShapeKind kind)
    {
        _activeShapeKind = kind;
        SelectTool(EditorTool.Shape);
    }

    private void UpdateSurfaceCursor()
    {
        EditorSurface.Cursor = _currentTool switch
        {
            EditorTool.Select => Cursors.Arrow,
            EditorTool.Text => Cursors.IBeam,
            _ => Cursors.Cross
        };
    }

    private static bool IsCircleShape(AnnotationShapeKind kind) =>
        kind is AnnotationShapeKind.Circle or AnnotationShapeKind.Ellipse;

    private void UpdateToolPropertyPanels()
    {
        bool isCropping = _currentTool == EditorTool.Crop;
        UpdateDeleteOrClearButton();
        CropFloatingBar.Visibility = isCropping ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CloseToolOptionsPopover()
    {
        ToolOptionsPopover.IsOpen = false;
        _popoverAnchorButton = null;
        _popoverTargetSlot = null;
    }

    private void OpenOrToggleToolOptionsPopover(UIElement anchorButton, ToolOptionSlot? slot, bool toggleIfSameAnchor)
    {
        if (toggleIfSameAnchor && ToolOptionsPopover.IsOpen && ReferenceEquals(_popoverAnchorButton, anchorButton))
        {
            CloseToolOptionsPopover();
            return;
        }

        Color displayColor;
        double displayThicknessLevel;

        if (slot is ToolOptionSlot s)
        {
            var style = _toolStyles[s];
            displayColor = style.Color;
            displayThicknessLevel = style.Thickness;
        }
        else if (_selectedAnnotation is TextAnnotation ta)
        {
            displayColor = ta.Color;
            displayThicknessLevel = FontSizeToThicknessLevel(ta.FontSize);
        }
        else if (_selectedAnnotation is not null)
        {
            displayColor = _selectedAnnotation.Color;
            displayThicknessLevel = _selectedAnnotation.StrokeThickness;
        }
        else
        {
            CloseToolOptionsPopover();
            return;
        }

        _popoverTargetSlot = slot;
        _popoverAnchorButton = anchorButton;

        _isSyncingUi = true;
        SelectMatchingColorSwatch(displayColor);
        SelectMatchingThickness(displayThicknessLevel);
        _isSyncingUi = false;

        ToolOptionsPopover.IsOpen = false;
        ToolOptionsPopover.PlacementTarget = anchorButton;
        ToolOptionsPopover.IsOpen = true;
    }

    private void OnWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!ToolOptionsPopover.IsOpen) return;

        if (e.OriginalSource is DependencyObject src &&
            (IsDescendantOf(src, ToolOptionsPopoverRoot) || IsDescendantOf(src, ToolButtonsPanel)))
        {
            return;
        }

        CloseToolOptionsPopover();
    }

    private static bool IsDescendantOf(DependencyObject? source, DependencyObject ancestor)
    {
        var current = source;
        while (current is not null)
        {
            if (ReferenceEquals(current, ancestor))
                return true;

            DependencyObject? parent = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);

            parent ??= LogicalTreeHelper.GetParent(current);
            current = parent;
        }
        return false;
    }

    private void SyncControlsToSelectedAnnotation()
    {
        if (_selectedAnnotation is null && _popoverTargetSlot is null && ToolOptionsPopover.IsOpen)
        {
            CloseToolOptionsPopover();
        }
        UpdateToolPropertyPanels();
    }

    private void SelectMatchingColorSwatch(Color c)
    {
        RadioButton[] swatches = [SwatchRed, SwatchAmber, SwatchGreen, SwatchBlue, SwatchWhite, SwatchBlack];
        bool matched = false;
        foreach (var sw in swatches)
        {
            if (sw.Tag is string hex && ColorConverter.ConvertFromString(hex) is Color sc && sc == c)
            {
                sw.IsChecked = true;
                matched = true;
            }
            else
            {
                sw.IsChecked = false;
            }
        }
        if (!matched)
        {
            foreach (var sw in swatches) sw.IsChecked = false;
        }
    }

    private void SelectMatchingThickness(double t)
    {
        if (t <= 2.5) Thick2Radio.IsChecked = true;
        else if (t <= 5.5) Thick4Radio.IsChecked = true;
        else Thick8Radio.IsChecked = true;
    }

    private static double FontSizeToThicknessLevel(double size) => size switch
    {
        <= 18 => 2.0,
        <= 26 => 4.0,
        _ => 8.0
    };

    private static double ThicknessToFontSize(double thickness) => thickness switch
    {
        <= 2.5 => 16.0,
        <= 5.0 => 22.0,
        _ => 32.0
    };

    private void OnToolButtonClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi) return;

        if (sender == ToolRectRadio)
        {
            bool wasActive = _currentTool == EditorTool.Shape && !IsCircleShape(_activeShapeKind);
            if (!wasActive) SelectShapeTool(AnnotationShapeKind.Rectangle);
            OpenOrToggleToolOptionsPopover(ToolRectRadio, ToolOptionSlot.Rect, toggleIfSameAnchor: wasActive);
        }
        else if (sender == ToolCircleRadio)
        {
            bool wasActive = _currentTool == EditorTool.Shape && IsCircleShape(_activeShapeKind);
            if (!wasActive) SelectShapeTool(AnnotationShapeKind.Ellipse);
            OpenOrToggleToolOptionsPopover(ToolCircleRadio, ToolOptionSlot.Circle, toggleIfSameAnchor: wasActive);
        }
        else if (sender == ToolBrushRadio)
        {
            bool wasActive = _currentTool == EditorTool.Brush;
            if (!wasActive) SelectTool(EditorTool.Brush);
            OpenOrToggleToolOptionsPopover(ToolBrushRadio, ToolOptionSlot.Brush, toggleIfSameAnchor: wasActive);
        }
        else if (sender == ToolArrowRadio)
        {
            bool wasActive = _currentTool == EditorTool.Arrow;
            if (!wasActive) SelectTool(EditorTool.Arrow);
            OpenOrToggleToolOptionsPopover(ToolArrowRadio, ToolOptionSlot.Arrow, toggleIfSameAnchor: wasActive);
        }
        else if (sender == ToolTextRadio)
        {
            bool wasActive = _currentTool == EditorTool.Text;
            if (!wasActive) SelectTool(EditorTool.Text);
            OpenOrToggleToolOptionsPopover(ToolTextRadio, ToolOptionSlot.Text, toggleIfSameAnchor: wasActive);
        }
        else if (sender == ToolCropRadio)
        {
            CloseToolOptionsPopover();
            SelectTool(EditorTool.Crop);
        }
        else if (sender == ToolSelectRadio)
        {
            if (_currentTool == EditorTool.Select && _selectedAnnotation is not null)
            {
                OpenOrToggleToolOptionsPopover(ToolSelectRadio, slot: null, toggleIfSameAnchor: true);
            }
            else
            {
                CloseToolOptionsPopover();
                SelectTool(EditorTool.Select);
            }
        }
    }

    private void OnColorSwatchChecked(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || sender is not RadioButton { Tag: string hex }) return;
        if (ColorConverter.ConvertFromString(hex) is not Color color) return;

        if (_popoverTargetSlot is ToolOptionSlot slot)
        {
            _toolStyles[slot].Color = color;
            if (slot == ToolOptionSlot.Text && InlineTextOverlayCanvas.Visibility == Visibility.Visible)
            {
                _inlineColor = color;
                UpdateInlineTextVisualStyle();
            }
        }
        else if (_currentTool == EditorTool.Select && _selectedAnnotation is not null && _selectedAnnotation.Color != color)
        {
            PushUndoSnapshot();
            _selectedAnnotation.Color = color;
            RefreshSurface();
        }
    }

    private void OnThicknessChecked(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || sender is not RadioButton { Tag: string s } || !double.TryParse(s, out double val)) return;

        if (_popoverTargetSlot is ToolOptionSlot slot)
        {
            _toolStyles[slot].Thickness = val;
            if (slot == ToolOptionSlot.Text && InlineTextOverlayCanvas.Visibility == Visibility.Visible)
            {
                _inlineFontSize = ThicknessToFontSize(val);
                UpdateInlineTextVisualStyle();
            }
            return;
        }

        if (_currentTool == EditorTool.Select && _selectedAnnotation is not null)
        {
            if (_selectedAnnotation is TextAnnotation t)
            {
                double size = ThicknessToFontSize(val);
                if (Math.Abs(t.FontSize - size) > 0.1)
                {
                    PushUndoSnapshot();
                    t.FontSize = size;
                    RefreshSurface();
                }
            }
            else if (_selectedAnnotation is BrushAnnotation or ArrowAnnotation or ShapeAnnotation &&
                     Math.Abs(_selectedAnnotation.StrokeThickness - val) > 0.1)
            {
                PushUndoSnapshot();
                _selectedAnnotation.StrokeThickness = val;
                RefreshSurface();
            }
        }
    }

    private void OnCropRatioChecked(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi) return;

        _activeCropAspect = CropRatio1x1Radio.IsChecked == true
            ? CropAspectPreset.Square1x1
            : CropRatio4x3Radio.IsChecked == true
                ? CropAspectPreset.Ratio4x3
                : CropRatio16x9Radio.IsChecked == true
                    ? CropAspectPreset.Ratio16x9
                    : CropAspectPreset.Free;

        if (_currentTool == EditorTool.Crop)
        {
            double? ratio = CropRegionHelper.GetAspectRatio(_activeCropAspect);
            if (ratio.HasValue)
            {
                _cropRect = CropRegionHelper.EnforceAspectRatio(
                    _cropRect, _baseImage.PixelWidth, _baseImage.PixelHeight, ratio);
                RefreshSurface();
            }
        }
    }

    #endregion

    #region Surface Pointer Interactions (Draw, Select, Resize, Crop, Text, Pan)

    private void OnViewportMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_isPanning && e.ChangedButton is MouseButton.Right or MouseButton.Middle)
        {
            StartPanning(e);
        }
    }

    private void OnViewportMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPanning) return;
        Point screenPt = e.GetPosition(CanvasScrollViewer);
        CanvasScrollViewer.ScrollToHorizontalOffset(_panStartHOffset - (screenPt.X - _panStartScreen.X));
        CanvasScrollViewer.ScrollToVerticalOffset(_panStartVOffset - (screenPt.Y - _panStartScreen.Y));
        e.Handled = true;
    }

    private void OnViewportMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isPanning && e.ChangedButton is MouseButton.Middle or MouseButton.Right or MouseButton.Left)
        {
            StopPanning();
            e.Handled = true;
        }
    }

    private void OnSurfaceMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
        {
            StartPanning(e);
        }
    }

    private void OnSurfaceMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isPanning && e.ChangedButton is MouseButton.Middle or MouseButton.Right)
        {
            StopPanning();
            e.Handled = true;
        }
    }

    private void OnSurfaceMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) || Keyboard.IsKeyDown(Key.Space))
        {
            StartPanning(e);
            return;
        }

        Point pt = e.GetPosition(EditorSurface);

        // If inline text is open, clicking anywhere outside commits it cleanly
        if (InlineTextOverlayCanvas.Visibility == Visibility.Visible)
        {
            CommitInlineText();
            if (_currentTool == EditorTool.Text)
                return;
        }

        if (_currentTool == EditorTool.Text)
        {
            HandleTextToolClick(pt);
            e.Handled = true;
            return;
        }

        if (_currentTool == EditorTool.Crop)
        {
            BeginCropDrag(pt);
            e.Handled = true;
            return;
        }

        if (_currentTool == EditorTool.Select)
        {
            if (e.ClickCount == 2 && HitTestTopAnnotation(pt) is TextAnnotation dblText)
            {
                BeginInlineTextEdit(dblText.Position, dblText);
                e.Handled = true;
                return;
            }

            // If OCR drawer is open with highlight boxes and user clicks an OCR line (without hitting an annotation)
            if (TryHandleOcrBoxClick(pt))
            {
                e.Handled = true;
                return;
            }

            BeginSelectionInteraction(pt);
            e.Handled = true;
            return;
        }

        // Drawing tools: Brush, Arrow, Shape
        _dragStartImg = ClampToImage(pt);
        _dragLastImg = _dragStartImg;
        _isDragging = true;
        _selectedAnnotation = null;

        switch (_currentTool)
        {
            case EditorTool.Brush:
            {
                var style = _toolStyles[ToolOptionSlot.Brush];
                _activeDraft = new BrushAnnotation
                {
                    Color = style.Color,
                    StrokeThickness = style.Thickness,
                    IsHighlighter = false,
                    Points = new List<Point> { _dragStartImg }
                };
                break;
            }

            case EditorTool.Arrow:
            {
                var style = _toolStyles[ToolOptionSlot.Arrow];
                _activeDraft = new ArrowAnnotation
                {
                    Color = style.Color,
                    StrokeThickness = style.Thickness,
                    StartPoint = _dragStartImg,
                    EndPoint = _dragStartImg
                };
                break;
            }

            case EditorTool.Shape:
            {
                var slot = IsCircleShape(_activeShapeKind) ? ToolOptionSlot.Circle : ToolOptionSlot.Rect;
                var style = _toolStyles[slot];
                _activeDraft = new ShapeAnnotation
                {
                    Color = style.Color,
                    StrokeThickness = style.Thickness,
                    ShapeKind = _activeShapeKind,
                    FillMode = ShapeFillMode.Outline,
                    StartPoint = _dragStartImg,
                    EndPoint = _dragStartImg
                };
                break;
            }
        }

        EditorSurface.CaptureMouse();
        RefreshSurface();
        e.Handled = true;
    }

    private void OnSurfaceMouseMove(object sender, MouseEventArgs e)
    {
        if (_isPanning)
        {
            Point screenPt = e.GetPosition(CanvasScrollViewer);
            CanvasScrollViewer.ScrollToHorizontalOffset(_panStartHOffset - (screenPt.X - _panStartScreen.X));
            CanvasScrollViewer.ScrollToVerticalOffset(_panStartVOffset - (screenPt.Y - _panStartScreen.Y));
            return;
        }

        Point pt = e.GetPosition(EditorSurface);

        if (!_isDragging)
        {
            UpdateHoverCursorAndOcr(pt);
            return;
        }

        if (_currentTool == EditorTool.Crop)
        {
            ContinueCropDrag(pt);
            return;
        }

        if (_currentTool == EditorTool.Select)
        {
            ContinueSelectionInteraction(pt);
            return;
        }

        Point clamped = ClampToImage(pt);
        bool shiftHeld = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        switch (_activeDraft)
        {
            case BrushAnnotation brush:
                if (AnnotationGeometryHelper.Distance(clamped, _dragLastImg) >= 1.5)
                {
                    brush.Points.Add(clamped);
                    _dragLastImg = clamped;
                }
                break;

            case ArrowAnnotation arrow:
                arrow.EndPoint = shiftHeld ? AnnotationGeometryHelper.SnapAngle45(_dragStartImg, clamped) : clamped;
                break;

            case ShapeAnnotation shape:
                if (shape.ShapeKind == AnnotationShapeKind.Line)
                {
                    shape.StartPoint = _dragStartImg;
                    shape.EndPoint = shiftHeld ? AnnotationGeometryHelper.SnapAngle45(_dragStartImg, clamped) : clamped;
                }
                else
                {
                    bool lockSquare = AnnotationGeometryHelper.IsSquareOrCircleLocked(shape.ShapeKind) || shiftHeld;
                    var (s, end) = AnnotationGeometryHelper.NormalizeShapeDrag(_dragStartImg, clamped, lockSquare);
                    shape.StartPoint = s;
                    shape.EndPoint = end;
                }
                break;
        }

        RefreshSurface();
    }

    private void OnSurfaceMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isPanning)
        {
            StopPanning();
            return;
        }

        if (!_isDragging) return;

        _isDragging = false;
        EditorSurface.ReleaseMouseCapture();

        if (_currentTool == EditorTool.Crop)
        {
            _activeCropHandle = CropHandle.None;
            _isDrawingNewCrop = false;
            RefreshSurface();
            return;
        }

        if (_currentTool == EditorTool.Select)
        {
            if (_selectionDidMutate && _selectionDragInitialSnapshot is not null)
            {
                _undoStack.Push(_selectionDragInitialSnapshot);
                _redoStack.Clear();
            }
            _selectionDragMode = SelectionDragMode.None;
            _selectionResizeHandle = CropHandle.None;
            _selectionDragInitialSnapshot = null;
            _selectionDidMutate = false;
            RefreshSurface();
            return;
        }

        if (_activeDraft is not null)
        {
            bool valid = _activeDraft switch
            {
                BrushAnnotation b => b.Points.Count >= 1,
                ArrowAnnotation a => AnnotationGeometryHelper.Distance(a.StartPoint, a.EndPoint) >= 4.0,
                ShapeAnnotation s when s.ShapeKind == AnnotationShapeKind.Line =>
                    AnnotationGeometryHelper.Distance(s.StartPoint, s.EndPoint) >= 4.0,
                ShapeAnnotation s => s.NormalizedRect.Width >= 3.0 || s.NormalizedRect.Height >= 3.0,
                _ => false
            };

            if (valid)
            {
                PushUndoSnapshot();
                _annotations.Add(_activeDraft);
            }

            _activeDraft = null;
            RefreshSurface();
        }
    }

    private void OnSurfaceMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging)
        {
            _isDragging = false;
            _activeDraft = null;
            _selectionDragMode = SelectionDragMode.None;
            _selectionDragInitialSnapshot = null;
            EditorSurface.ReleaseMouseCapture();
            RefreshSurface();
            e.Handled = true;
            return;
        }

        if (InlineTextOverlayCanvas.Visibility == Visibility.Visible)
        {
            CommitInlineText();
            e.Handled = true;
            return;
        }

        StartPanning(e);
    }

    private void StartPanning(MouseButtonEventArgs e)
    {
        _isPanning = true;
        _panStartScreen = e.GetPosition(CanvasScrollViewer);
        _panStartHOffset = CanvasScrollViewer.HorizontalOffset;
        _panStartVOffset = CanvasScrollViewer.VerticalOffset;
        CanvasScrollViewer.Cursor = Cursors.ScrollAll;
        CanvasScrollViewer.CaptureMouse();
        e.Handled = true;
    }

    private void StopPanning()
    {
        if (!_isPanning) return;
        _isPanning = false;
        CanvasScrollViewer.ReleaseMouseCapture();
        CanvasScrollViewer.Cursor = null;
        UpdateSurfaceCursor();
    }

    private void UpdateHoverCursorAndOcr(Point pt)
    {
        if (_currentTool == EditorTool.Crop)
        {
            var handle = EditorCanvasSurface.HitTestCropHandle(_cropRect, pt, _zoom);
            EditorSurface.Cursor = HandleToCursor(handle, defaultCursor: Cursors.Cross);
            return;
        }

        if (_currentTool == EditorTool.Select)
        {
            if (_selectedAnnotation is ArrowAnnotation arrow)
            {
                double r = 10.0 / Math.Clamp(_zoom, 0.1, 10.0);
                if (AnnotationGeometryHelper.Distance(pt, arrow.StartPoint) <= r ||
                    AnnotationGeometryHelper.Distance(pt, arrow.EndPoint) <= r)
                {
                    EditorSurface.Cursor = Cursors.Hand;
                    return;
                }
            }
            else if (_selectedAnnotation is ShapeAnnotation { ShapeKind: AnnotationShapeKind.Line } line)
            {
                double r = 10.0 / Math.Clamp(_zoom, 0.1, 10.0);
                if (AnnotationGeometryHelper.Distance(pt, line.StartPoint) <= r ||
                    AnnotationGeometryHelper.Distance(pt, line.EndPoint) <= r)
                {
                    EditorSurface.Cursor = Cursors.Hand;
                    return;
                }
            }
            else if (_selectedAnnotation is not null && _selectedAnnotation.SupportsResize)
            {
                var handle = EditorCanvasSurface.HitTestSelectionHandle(_selectedAnnotation.GetBounds(), pt, _zoom);
                if (handle != CropHandle.None)
                {
                    EditorSurface.Cursor = HandleToCursor(handle, Cursors.SizeAll);
                    return;
                }
            }

            var hit = HitTestTopAnnotation(pt);
            if (hit is not null)
            {
                EditorSurface.Cursor = Cursors.SizeAll;
                SetHoveredOcrIndex(-1);
                return;
            }

            if (OcrDrawerPanel.Visibility == Visibility.Visible && OcrHighlightToggle.IsChecked == true)
            {
                int idx = HitTestOcrLineIndex(pt);
                SetHoveredOcrIndex(idx);
                EditorSurface.Cursor = idx >= 0 ? Cursors.Hand : Cursors.Arrow;
                return;
            }

            SetHoveredOcrIndex(-1);
            EditorSurface.Cursor = Cursors.Arrow;
        }
    }

    private static Cursor HandleToCursor(CropHandle handle, Cursor defaultCursor) => handle switch
    {
        CropHandle.TopLeft or CropHandle.BottomRight => Cursors.SizeNWSE,
        CropHandle.TopRight or CropHandle.BottomLeft => Cursors.SizeNESW,
        CropHandle.Top or CropHandle.Bottom => Cursors.SizeNS,
        CropHandle.Left or CropHandle.Right => Cursors.SizeWE,
        CropHandle.Move => Cursors.SizeAll,
        _ => defaultCursor
    };

    #endregion

    #region Selection & Object Editing

    private AnnotationItem? HitTestTopAnnotation(Point pt)
    {
        double tol = 7.0 / Math.Clamp(_zoom, 0.1, 10.0);
        for (int i = _annotations.Count - 1; i >= 0; i--)
        {
            if (_annotations[i].HitTest(pt, tol))
                return _annotations[i];
        }
        return null;
    }

    private void BeginSelectionInteraction(Point pt)
    {
        _selectionDragInitialSnapshot = new EditorSnapshot(
            _baseImage,
            _annotations.Select(a => a.Clone()).ToList());
        _selectionDidMutate = false;
        _dragStartImg = pt;

        // 1. Check endpoint handles on selected Arrow / Line
        if (_selectedAnnotation is ArrowAnnotation arrow)
        {
            double hitR = 10.0 / Math.Clamp(_zoom, 0.1, 10.0);
            if (AnnotationGeometryHelper.Distance(pt, arrow.StartPoint) <= hitR)
            {
                _selectionDragMode = SelectionDragMode.ArrowStart;
                _isDragging = true;
                EditorSurface.CaptureMouse();
                return;
            }
            if (AnnotationGeometryHelper.Distance(pt, arrow.EndPoint) <= hitR)
            {
                _selectionDragMode = SelectionDragMode.ArrowEnd;
                _isDragging = true;
                EditorSurface.CaptureMouse();
                return;
            }
        }
        else if (_selectedAnnotation is ShapeAnnotation { ShapeKind: AnnotationShapeKind.Line } line)
        {
            double hitR = 10.0 / Math.Clamp(_zoom, 0.1, 10.0);
            if (AnnotationGeometryHelper.Distance(pt, line.StartPoint) <= hitR)
            {
                _selectionDragMode = SelectionDragMode.ArrowStart;
                _isDragging = true;
                EditorSurface.CaptureMouse();
                return;
            }
            if (AnnotationGeometryHelper.Distance(pt, line.EndPoint) <= hitR)
            {
                _selectionDragMode = SelectionDragMode.ArrowEnd;
                _isDragging = true;
                EditorSurface.CaptureMouse();
                return;
            }
        }
        else if (_selectedAnnotation is not null && _selectedAnnotation.SupportsResize)
        {
            var handle = EditorCanvasSurface.HitTestSelectionHandle(_selectedAnnotation.GetBounds(), pt, _zoom);
            if (handle != CropHandle.None)
            {
                _selectionDragMode = SelectionDragMode.ResizeBounds;
                _selectionResizeHandle = handle;
                _selectionStartBounds = _selectedAnnotation is ShapeAnnotation sa
                    ? sa.NormalizedRect
                    : _selectedAnnotation.GetBounds();
                _isDragging = true;
                EditorSurface.CaptureMouse();
                return;
            }
        }

        // 2. Hit test annotations
        var hit = HitTestTopAnnotation(pt);
        _selectedAnnotation = hit;
        SyncControlsToSelectedAnnotation();

        if (hit is not null)
        {
            _selectionDragMode = SelectionDragMode.Move;
            _dragLastImg = pt;
            _isDragging = true;
            EditorSurface.CaptureMouse();
        }

        RefreshSurface();
    }

    private void ContinueSelectionInteraction(Point pt)
    {
        if (_selectedAnnotation is null) return;

        Point clamped = ClampToImage(pt);
        bool shiftHeld = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        switch (_selectionDragMode)
        {
            case SelectionDragMode.Move:
            {
                double dx = pt.X - _dragLastImg.X;
                double dy = pt.Y - _dragLastImg.Y;
                if (Math.Abs(dx) > 0.01 || Math.Abs(dy) > 0.01)
                {
                    _selectedAnnotation.Translate(dx, dy);
                    _dragLastImg = pt;
                    _selectionDidMutate = true;
                }
                break;
            }

            case SelectionDragMode.ArrowStart:
            {
                if (_selectedAnnotation is ArrowAnnotation a)
                {
                    a.StartPoint = shiftHeld ? AnnotationGeometryHelper.SnapAngle45(a.EndPoint, clamped) : clamped;
                    _selectionDidMutate = true;
                }
                else if (_selectedAnnotation is ShapeAnnotation s)
                {
                    s.StartPoint = shiftHeld ? AnnotationGeometryHelper.SnapAngle45(s.EndPoint, clamped) : clamped;
                    _selectionDidMutate = true;
                }
                break;
            }

            case SelectionDragMode.ArrowEnd:
            {
                if (_selectedAnnotation is ArrowAnnotation a)
                {
                    a.EndPoint = shiftHeld ? AnnotationGeometryHelper.SnapAngle45(a.StartPoint, clamped) : clamped;
                    _selectionDidMutate = true;
                }
                else if (_selectedAnnotation is ShapeAnnotation s)
                {
                    s.EndPoint = shiftHeld ? AnnotationGeometryHelper.SnapAngle45(s.StartPoint, clamped) : clamped;
                    _selectionDidMutate = true;
                }
                break;
            }

            case SelectionDragMode.ResizeBounds:
            {
                Vector delta = pt - _dragStartImg;
                double? lockAspect = null;
                if (_selectedAnnotation is ShapeAnnotation s &&
                    (AnnotationGeometryHelper.IsSquareOrCircleLocked(s.ShapeKind) || shiftHeld))
                {
                    lockAspect = 1.0;
                }

                Rect resized = CropRegionHelper.ResizeCropRect(
                    _selectionStartBounds,
                    _selectionResizeHandle,
                    delta,
                    _baseImage.PixelWidth,
                    _baseImage.PixelHeight,
                    lockAspect,
                    minSize: 6.0);

                _selectedAnnotation.ResizeToBounds(resized);
                _selectionDidMutate = true;
                break;
            }
        }

        RefreshSurface();
    }

    private void DeleteSelectedAnnotation()
    {
        if (_selectedAnnotation is null) return;
        PushUndoSnapshot();
        _annotations.Remove(_selectedAnnotation);
        _selectedAnnotation = null;
        UpdateToolPropertyPanels();
        RefreshSurface();
    }

    #endregion

    #region Secondary Crop Logic

    private void ResetCropRectToFull()
    {
        _cropRect = new Rect(0, 0, _baseImage.PixelWidth, _baseImage.PixelHeight);
        double? ratio = CropRegionHelper.GetAspectRatio(_activeCropAspect);
        if (ratio.HasValue)
        {
            _cropRect = CropRegionHelper.EnforceAspectRatio(
                _cropRect, _baseImage.PixelWidth, _baseImage.PixelHeight, ratio);
        }
        UpdateCropDimensionsDisplay();
    }

    private void UpdateCropDimensionsDisplay()
    {
        if (_currentTool != EditorTool.Crop || _cropRect.IsEmpty) return;
        var px = CropRegionHelper.ToPixelInt32Rect(_cropRect, _baseImage.PixelWidth, _baseImage.PixelHeight);
        CropDimensionsText.Text = $"{px.Width} × {px.Height} px";
    }

    private void BeginCropDrag(Point pt)
    {
        Point clamped = ClampToImage(pt);
        _dragStartImg = clamped;
        _cropDragStartRect = _cropRect;

        var handle = EditorCanvasSurface.HitTestCropHandle(_cropRect, clamped, _zoom);
        bool isFullImageCrop =
            Math.Abs(_cropRect.X) < 1 &&
            Math.Abs(_cropRect.Y) < 1 &&
            Math.Abs(_cropRect.Width - _baseImage.PixelWidth) < 2 &&
            Math.Abs(_cropRect.Height - _baseImage.PixelHeight) < 2;

        if (handle == CropHandle.None || (handle == CropHandle.Move && isFullImageCrop))
        {
            _isDrawingNewCrop = true;
            _activeCropHandle = CropHandle.None;
            _cropRect = new Rect(clamped, new Size(1, 1));
        }
        else
        {
            _isDrawingNewCrop = false;
            _activeCropHandle = handle;
        }

        _isDragging = true;
        EditorSurface.CaptureMouse();
        RefreshSurface();
    }

    private void ContinueCropDrag(Point pt)
    {
        Point clamped = ClampToImage(pt);
        double? ratio = CropRegionHelper.GetAspectRatio(_activeCropAspect);

        if (_isDrawingNewCrop)
        {
            bool lockSquare = ratio.HasValue && Math.Abs(ratio.Value - 1.0) < 0.001;
            if (lockSquare || Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                var (s, e) = AnnotationGeometryHelper.NormalizeShapeDrag(_dragStartImg, clamped, true);
                e = ClampToImage(e);
                var raw = new Rect(
                    Math.Min(s.X, e.X),
                    Math.Min(s.Y, e.Y),
                    Math.Abs(e.X - s.X),
                    Math.Abs(e.Y - s.Y));
                _cropRect = CropRegionHelper.EnforceAspectRatio(raw, _baseImage.PixelWidth, _baseImage.PixelHeight, 1.0);
            }
            else if (ratio.HasValue)
            {
                double dx = clamped.X - _dragStartImg.X;
                double dy = clamped.Y - _dragStartImg.Y;
                double w = Math.Max(1, Math.Abs(dx));
                double h = w / ratio.Value;
                if (Math.Abs(dy) > h)
                {
                    h = Math.Max(1, Math.Abs(dy));
                    w = h * ratio.Value;
                }
                double left = dx >= 0 ? _dragStartImg.X : _dragStartImg.X - w;
                double top = dy >= 0 ? _dragStartImg.Y : _dragStartImg.Y - h;
                _cropRect = CropRegionHelper.ClampRectToBounds(
                    new Rect(left, top, w, h), _baseImage.PixelWidth, _baseImage.PixelHeight, 4.0);
            }
            else
            {
                _cropRect = new Rect(
                    Math.Min(_dragStartImg.X, clamped.X),
                    Math.Min(_dragStartImg.Y, clamped.Y),
                    Math.Max(1, Math.Abs(clamped.X - _dragStartImg.X)),
                    Math.Max(1, Math.Abs(clamped.Y - _dragStartImg.Y)));
            }
        }
        else
        {
            Vector delta = clamped - _dragStartImg;
            _cropRect = CropRegionHelper.ResizeCropRect(
                _cropDragStartRect,
                _activeCropHandle,
                delta,
                _baseImage.PixelWidth,
                _baseImage.PixelHeight,
                ratio);
        }

        RefreshSurface();
    }

    private void ApplySecondaryCrop()
    {
        if (_currentTool != EditorTool.Crop || _cropRect.IsEmpty) return;

        var pixelRect = CropRegionHelper.ToPixelInt32Rect(_cropRect, _baseImage.PixelWidth, _baseImage.PixelHeight);
        if (pixelRect.Width < 2 || pixelRect.Height < 2)
        {
            ShowEditorSnackbar("裁切区域过小");
            return;
        }

        if (pixelRect.X == 0 && pixelRect.Y == 0 &&
            pixelRect.Width == _baseImage.PixelWidth && pixelRect.Height == _baseImage.PixelHeight)
        {
            SelectTool(EditorTool.Select);
            return;
        }

        PushUndoSnapshot();

        var croppedBase = _renderService.CropBitmap(_baseImage, pixelRect);
        for (int i = _annotations.Count - 1; i >= 0; i--)
        {
            _annotations[i].Translate(-pixelRect.X, -pixelRect.Y);
            var b = _annotations[i].GetBounds();
            if (b.IsEmpty || !b.IntersectsWith(new Rect(0, 0, croppedBase.PixelWidth, croppedBase.PixelHeight)))
            {
                _annotations.RemoveAt(i);
            }
        }

        ClearOcrCache();
        ApplyBaseImageToSurface(croppedBase);
        SelectTool(EditorTool.Select);
        FitImageOrDefaultZoom();
        ShowEditorSnackbar($"已裁切至 {croppedBase.PixelWidth} × {croppedBase.PixelHeight} px");
    }

    private void OnApplyCropClick(object sender, RoutedEventArgs e) => ApplySecondaryCrop();
    private void OnCancelCropClick(object sender, RoutedEventArgs e) => SelectTool(EditorTool.Select);

    #endregion

    #region Inline Text Placement & Editing

    private void HandleTextToolClick(Point pt)
    {
        if (HitTestTopAnnotation(pt) is TextAnnotation existing)
        {
            BeginInlineTextEdit(existing.Position, existing);
            return;
        }

        BeginInlineTextEdit(pt, existing: null);
    }

    private void BeginInlineTextEdit(Point position, TextAnnotation? existing)
    {
        _editingTextTarget = existing;
        if (existing is not null)
        {
            _inlineColor = existing.Color;
            _inlineFontSize = existing.FontSize;
            _inlineTextBold = existing.IsBold;
            _inlineBackdropMode = existing.BackdropMode;
        }
        else
        {
            var textStyle = _toolStyles[ToolOptionSlot.Text];
            _inlineColor = textStyle.Color;
            _inlineFontSize = ThicknessToFontSize(textStyle.Thickness);
            _inlineTextBold = true;
            _inlineBackdropMode = TextBackdropMode.Pill;
        }

        _inlineTextPosition = new Point(
            Math.Clamp(position.X, 4, Math.Max(4, _baseImage.PixelWidth - 64)),
            Math.Clamp(position.Y, 4, Math.Max(4, _baseImage.PixelHeight - 36)));

        Canvas.SetLeft(InlineTextContainer, _inlineTextPosition.X);
        Canvas.SetTop(InlineTextContainer, _inlineTextPosition.Y);

        InlineTextBox.Text = existing?.Text ?? string.Empty;
        UpdateInlineTextVisualStyle();

        InlineTextOverlayCanvas.Visibility = Visibility.Visible;
        RefreshSurface();

        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            InlineTextBox.Focus();
            InlineTextBox.CaretIndex = InlineTextBox.Text.Length;
        });
    }

    private void UpdateInlineTextVisualStyle()
    {
        InlineTextBox.FontSize = _inlineFontSize;
        InlineTextBox.FontWeight = _inlineTextBold ? FontWeights.SemiBold : FontWeights.Normal;
        InlineTextBox.Foreground = new SolidColorBrush(_inlineColor);
        InlineTextBox.CaretBrush = new SolidColorBrush(_inlineColor);

        if (_inlineBackdropMode == TextBackdropMode.Pill)
        {
            bool lightText = AnnotationRenderer.IsLightColor(_inlineColor);
            InlineTextContainer.Background = new SolidColorBrush(lightText
                ? Color.FromArgb(215, 24, 24, 27)
                : Color.FromArgb(236, 255, 255, 255));
            InlineTextContainer.BorderBrush = new SolidColorBrush(ThemeManager.CurrentAccentColor);
            InlineTextContainer.Padding = new Thickness(AnnotationRenderer.TextPadX - 1, AnnotationRenderer.TextPadY - 1, AnnotationRenderer.TextPadX - 1, AnnotationRenderer.TextPadY - 1);
            InlineTextContainer.CornerRadius = new CornerRadius(Math.Clamp(_inlineFontSize * 0.38, 6, 14));
        }
        else
        {
            InlineTextContainer.Background = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0));
            InlineTextContainer.BorderBrush = new SolidColorBrush(ThemeManager.CurrentAccentColor);
            InlineTextContainer.Padding = new Thickness(2, 1, 2, 1);
            InlineTextContainer.CornerRadius = new CornerRadius(6);
        }
    }

    private void CommitInlineText()
    {
        if (InlineTextOverlayCanvas.Visibility != Visibility.Visible)
            return;

        string text = InlineTextBox.Text.TrimEnd('\r', '\n');
        InlineTextOverlayCanvas.Visibility = Visibility.Collapsed;
        InlineTextBox.Text = string.Empty;

        if (_editingTextTarget is not null)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                PushUndoSnapshot();
                _annotations.Remove(_editingTextTarget);
                if (ReferenceEquals(_selectedAnnotation, _editingTextTarget))
                    _selectedAnnotation = null;
            }
            else
            {
                bool changed =
                    !string.Equals(_editingTextTarget.Text, text, StringComparison.Ordinal) ||
                    _editingTextTarget.Color != _inlineColor ||
                    Math.Abs(_editingTextTarget.FontSize - _inlineFontSize) > 0.1 ||
                    _editingTextTarget.IsBold != _inlineTextBold ||
                    _editingTextTarget.BackdropMode != _inlineBackdropMode;

                if (changed)
                {
                    PushUndoSnapshot();
                    _editingTextTarget.Text = text;
                    _editingTextTarget.Color = _inlineColor;
                    _editingTextTarget.FontSize = _inlineFontSize;
                    _editingTextTarget.IsBold = _inlineTextBold;
                    _editingTextTarget.BackdropMode = _inlineBackdropMode;
                }
            }

            _editingTextTarget = null;
        }
        else if (!string.IsNullOrWhiteSpace(text))
        {
            PushUndoSnapshot();
            var created = new TextAnnotation
            {
                Position = _inlineTextPosition,
                Text = text,
                Color = _inlineColor,
                FontSize = _inlineFontSize,
                IsBold = _inlineTextBold,
                BackdropMode = _inlineBackdropMode
            };
            _annotations.Add(created);
        }

        RefreshSurface();
        Focus();
    }

    private void CancelInlineText()
    {
        InlineTextOverlayCanvas.Visibility = Visibility.Collapsed;
        InlineTextBox.Text = string.Empty;
        _editingTextTarget = null;
        RefreshSurface();
        Focus();
    }

    private void OnInlineTextBoxPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CancelInlineText();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            CommitInlineText();
            e.Handled = true;
        }
    }

    private void OnInlineTextBoxChanged(object sender, TextChangedEventArgs e)
    {
        // Keep container within comfortable bounds without clipping text input
    }

    #endregion

    #region OCR Extraction

    private void ClearOcrCache()
    {
        _ocrLines = Array.Empty<OcrLineInfo>();
        _lastOcrBaseImage = null;
        _hoveredOcrIndex = -1;
    }

    private async void OnOcrToggleClick(object sender, RoutedEventArgs e)
    {
        CloseToolOptionsPopover();
        bool open = OcrDrawerPanel.Visibility != Visibility.Visible;
        SetOcrPanelOpen(open);
        if (open)
        {
            string selectedTag = OcrLanguageCombo.SelectedValue as string ?? OcrService.AutoLanguageTag;
            if (!ReferenceEquals(_lastOcrBaseImage, _baseImage) || !string.Equals(_lastOcrLangTag, selectedTag, StringComparison.Ordinal))
            {
                await RunOcrAsync();
            }
        }
    }

    private void SetOcrPanelOpen(bool open)
    {
        OcrDrawerPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        OcrPanelToggle.IsChecked = open;
        RefreshSurface();
    }

    private void OnCloseOcrPanelClick(object sender, RoutedEventArgs e) => SetOcrPanelOpen(false);

    private async void OnOcrLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || OcrDrawerPanel.Visibility != Visibility.Visible) return;
        await RunOcrAsync();
    }

    private async void OnRunOcrClick(object sender, RoutedEventArgs e)
    {
        await RunOcrAsync();
    }

    private void OnOcrHighlightToggleClick(object sender, RoutedEventArgs e) => RefreshSurface();

    private async Task RunOcrAsync()
    {
        _ocrCts?.Cancel();
        _ocrCts?.Dispose();
        _ocrCts = new CancellationTokenSource();
        var token = _ocrCts.Token;

        string langTag = OcrLanguageCombo.SelectedValue as string ?? OcrService.AutoLanguageTag;
        OcrStatusText.Text = "识别中...";
        OcrEmptyTitle.Text = "正在识别图片文字...";
        OcrEmptySubtitle.Text = "使用系统内置文字识别引擎";
        OcrEmptyState.Visibility = string.IsNullOrEmpty(OcrResultTextBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        CopyAllOcrButton.IsEnabled = false;

        try
        {
            var result = await _ocrService.RecognizeAsync(_baseImage, langTag, token);
            if (token.IsCancellationRequested) return;

            _lastOcrBaseImage = _baseImage;
            _lastOcrLangTag = langTag;

            if (!result.Success)
            {
                _ocrLines = Array.Empty<OcrLineInfo>();
                OcrResultTextBox.Text = string.Empty;
                OcrStatusText.Text = "识别失败";
                OcrEmptyTitle.Text = result.ErrorMessage ?? "未能完成文字识别";
                OcrEmptySubtitle.Text = "可尝试切换下方识别语言后重试";
            }
            else if (string.IsNullOrWhiteSpace(result.Text))
            {
                _ocrLines = Array.Empty<OcrLineInfo>();
                OcrResultTextBox.Text = string.Empty;
                OcrStatusText.Text = "无文字";
                OcrEmptyTitle.Text = "未检测到文字";
                OcrEmptySubtitle.Text = $"当前语言：{result.LanguageDisplayName}，可尝试切换语言重试";
            }
            else
            {
                _ocrLines = result.Lines;
                OcrResultTextBox.Text = result.Text;
                OcrStatusText.Text = $"{result.Lines.Count} 行";
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            _ocrLines = Array.Empty<OcrLineInfo>();
            OcrStatusText.Text = "识别异常";
            OcrEmptyTitle.Text = "识别过程中出现异常";
            OcrEmptySubtitle.Text = ex.Message;
        }
        finally
        {
            UpdateOcrTextAndCopyUi();
            RefreshSurface();
        }
    }

    private void OnOcrSelectionChanged(object sender, RoutedEventArgs e) => UpdateOcrTextAndCopyUi();

    private void OnOcrTextChanged(object sender, TextChangedEventArgs e) => UpdateOcrTextAndCopyUi();

    private void UpdateOcrTextAndCopyUi()
    {
        bool hasText = !string.IsNullOrWhiteSpace(OcrResultTextBox.Text);
        bool hasSelection = !string.IsNullOrEmpty(OcrResultTextBox.SelectedText);
        OcrEmptyState.Visibility = string.IsNullOrEmpty(OcrResultTextBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        CopyAllOcrButton.IsEnabled = hasText;
        CopyOcrButtonText.Text = hasSelection ? "复制选中" : "复制全部";
    }

    private int HitTestOcrLineIndex(Point pt)
    {
        for (int i = 0; i < _ocrLines.Count; i++)
        {
            if (_ocrLines[i].Bounds.Contains(pt))
                return i;
        }
        return -1;
    }

    private void SetHoveredOcrIndex(int idx)
    {
        if (_hoveredOcrIndex == idx) return;
        _hoveredOcrIndex = idx;
        CanvasSurface.HoveredOcrIndex = idx;
        CanvasSurface.Refresh();
    }

    private bool TryHandleOcrBoxClick(Point pt)
    {
        if (OcrDrawerPanel.Visibility != Visibility.Visible || OcrHighlightToggle.IsChecked != true)
            return false;

        // Prioritize annotations if any annotation is under cursor
        if (HitTestTopAnnotation(pt) is not null)
            return false;

        int idx = HitTestOcrLineIndex(pt);
        if (idx < 0)
            return false;

        string lineText = _ocrLines[idx].Text;
        if (_clipboardService.TryCopyText(lineText))
        {
            ShowEditorSnackbar($"已复制该行: {(lineText.Length > 26 ? lineText[..26] + "…" : lineText)}");
        }
        return true;
    }

    private void OnCopyAllOcrClick(object sender, RoutedEventArgs e)
    {
        string selected = OcrResultTextBox.SelectedText;
        bool isSelection = !string.IsNullOrEmpty(selected);
        string textToCopy = isSelection ? selected : OcrResultTextBox.Text;
        if (string.IsNullOrWhiteSpace(textToCopy))
        {
            ShowEditorSnackbar("暂无可复制的识别文字");
            return;
        }

        if (_clipboardService.TryCopyText(textToCopy))
        {
            ShowEditorSnackbar(isSelection
                ? $"已复制选中文字 ({textToCopy.Length} 字)"
                : $"已复制全部识别文字 ({textToCopy.Length} 字)");
        }
        else
        {
            ShowEditorSnackbar("写入剪贴板失败");
        }
    }

    #endregion

    #region Export, Save, History & Window Actions

    private BitmapSource RenderFinalImage()
    {
        CommitInlineText();
        return _renderService.RenderAnnotatedBitmap(_baseImage, _annotations);
    }

    private void OnUndoClick(object sender, RoutedEventArgs e) => PerformUndo();
    private void OnRedoClick(object sender, RoutedEventArgs e) => PerformRedo();

    private void OnDeleteOrClearClick(object sender, RoutedEventArgs e)
    {
        if (_currentTool == EditorTool.Select && _selectedAnnotation is not null)
        {
            DeleteSelectedAnnotation();
            return;
        }

        OnClearAllClick(sender, e);
    }

    private void OnClearAllClick(object sender, RoutedEventArgs e)
    {
        CommitInlineText();
        if (_annotations.Count == 0) return;

        PushUndoSnapshot();
        _annotations.Clear();
        _selectedAnnotation = null;
        UpdateToolPropertyPanels();
        RefreshSurface();
        ShowEditorSnackbar("已清空全部标注");
    }

    private void OnCopyKeepOpenClick(object sender, RoutedEventArgs e)
    {
        var rendered = RenderFinalImage();
        if (_clipboardService.TryCopyImage(rendered, out string? error))
        {
            if (_onImageExported is not null)
                _sessionRecord = _onImageExported(rendered, _sessionRecord, false);

            ShowEditorSnackbar($"已复制到剪贴板 ({rendered.PixelWidth} × {rendered.PixelHeight} px)");
        }
        else
        {
            ShowEditorSnackbar(error ?? "复制失败");
        }
    }

    private void OnDoneAndCopyClick(object sender, RoutedEventArgs e)
    {
        var rendered = RenderFinalImage();
        if (_clipboardService.TryCopyImage(rendered, out string? error))
        {
            if (_onImageExported is not null)
                _sessionRecord = _onImageExported(rendered, _sessionRecord, true);

            _forceClose = true;
            Close();
        }
        else
        {
            ShowEditorSnackbar(error ?? "复制失败");
        }
    }

    private void OnSaveAsClick(object sender, RoutedEventArgs e)
    {
        var rendered = RenderFinalImage();
        var timestamp = _sessionRecord?.CapturedAt ?? DateTime.Now;
        var dialog = new SaveFileDialog
        {
            Title = "保存编辑后的截图",
            Filter = "PNG 图片 (*.png)|*.png",
            FileName = $"Snip_{timestamp:yyyyMMdd_HHmmss}.png",
            DefaultExt = ".png"
        };

        if (dialog.ShowDialog(this) == true)
        {
            try
            {
                _screenCaptureService.SaveAsPng(rendered, dialog.FileName);
                if (_onImageSavedToFile is not null)
                    _sessionRecord = _onImageSavedToFile(rendered, _sessionRecord, dialog.FileName);

                ShowEditorSnackbar($"已保存至 {System.IO.Path.GetFileName(dialog.FileName)}");
            }
            catch (Exception ex)
            {
                ShowEditorSnackbar($"保存失败: {ex.Message}");
            }
        }
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeRestoreClick(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        bool isMax = WindowState == WindowState.Maximized;
        RootWindowBorder.Padding = isMax ? new Thickness(7) : new Thickness(0);
        RootWindowBorder.BorderThickness = isMax ? new Thickness(0) : new Thickness(1);
        MaximizeRestoreButton.Tag = (Geometry)FindResource(isMax ? "LineIconRestore" : "LineIconMaximize");
        MaximizeRestoreButton.ToolTip = isMax ? "向下还原" : "最大化";
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        CloseToolOptionsPopover();
        if (!_forceClose)
        {
            var rendered = RenderFinalImage();
            if (_clipboardService.TryCopyImage(rendered, out _) && _onImageExported is not null)
            {
                _sessionRecord = _onImageExported(rendered, _sessionRecord, true);
            }
            _forceClose = true;
        }
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Let inline text box, OCR text box, or open ComboBox dropdowns handle keyboard input normally
        if (Keyboard.FocusedElement is TextBox ||
            OcrLanguageCombo.IsDropDownOpen)
            return;

        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        if (ctrl && e.Key == Key.Z)
        {
            if (shift) PerformRedo();
            else PerformUndo();
            e.Handled = true;
            return;
        }
        if (ctrl && e.Key == Key.Y)
        {
            PerformRedo();
            e.Handled = true;
            return;
        }
        if (ctrl && e.Key == Key.C)
        {
            OnCopyKeepOpenClick(sender, e);
            e.Handled = true;
            return;
        }
        if (ctrl && e.Key == Key.S)
        {
            OnSaveAsClick(sender, e);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            if (_currentTool == EditorTool.Crop)
                ApplySecondaryCrop();
            else
                OnDoneAndCopyClick(sender, e);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            if (ToolOptionsPopover.IsOpen)
            {
                CloseToolOptionsPopover();
            }
            else if (_currentTool == EditorTool.Crop)
            {
                SelectTool(EditorTool.Select);
            }
            else
            {
                Close();
            }
            e.Handled = true;
            return;
        }

        if (e.Key is Key.Delete or Key.Back && _currentTool == EditorTool.Select && _selectedAnnotation is not null)
        {
            DeleteSelectedAnnotation();
            e.Handled = true;
            return;
        }

        if (!ctrl && Keyboard.Modifiers == ModifierKeys.None)
        {
            switch (e.Key)
            {
                case Key.R: CloseToolOptionsPopover(); SelectShapeTool(AnnotationShapeKind.Rectangle); e.Handled = true; break;
                case Key.E: CloseToolOptionsPopover(); SelectShapeTool(AnnotationShapeKind.Ellipse); e.Handled = true; break;
                case Key.P: CloseToolOptionsPopover(); SelectTool(EditorTool.Brush); e.Handled = true; break;
                case Key.A: CloseToolOptionsPopover(); SelectTool(EditorTool.Arrow); e.Handled = true; break;
                case Key.T: CloseToolOptionsPopover(); SelectTool(EditorTool.Text); e.Handled = true; break;
                case Key.O: OnOcrToggleClick(sender, e); e.Handled = true; break;
                case Key.C: CloseToolOptionsPopover(); SelectTool(EditorTool.Crop); e.Handled = true; break;
                case Key.V: CloseToolOptionsPopover(); SelectTool(EditorTool.Select); e.Handled = true; break;
            }
        }
    }

    private Point ClampToImage(Point pt) => new(
        Math.Clamp(pt.X, 0, _baseImage.PixelWidth),
        Math.Clamp(pt.Y, 0, _baseImage.PixelHeight));

    private void ShowEditorSnackbar(string message)
    {
        EditorSnackbarText.Text = message;
        EditorSnackbar.Visibility = Visibility.Visible;
        _snackbarTimer.Stop();
        _snackbarTimer.Start();
    }

    #endregion
}
