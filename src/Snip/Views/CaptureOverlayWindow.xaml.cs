using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Snip.Models;
using Snip.Native;
using Snip.Services;

namespace Snip.Views;

public enum CaptureOverlayOutcome
{
    Cancelled,
    RegionSelected,
    EditRegionSelected,
    ColorPicked
}

public partial class CaptureOverlayWindow : Window
{
    private const int MinSelectionPixels = 4;
    private const int MagnifierSampleHalfWidth = 14;  // 29x21 physical pixels -> ~5x crisp zoom
    private const int MagnifierSampleHalfHeight = 10;
    private const int WindowEdgeSnapPixels = 10;

    private readonly CapturedDesktop _desktop;
    private readonly bool _showMagnifier;
    private readonly bool _autoDetectWindows;
    private readonly HotkeyBinding _colorPickHotkey;
    private readonly string _colorPickKeyDisplay;

    private MouseButton? _activeDragButton;
    private bool _hasDraggedThreshold;
    private Point _dragStartLogical;
    private Point _currentLogical;
    private Int32Rect _hoveredWindowPhysicalRect = Int32Rect.Empty;
    private Int32Rect _hoveredRectAtPress = Int32Rect.Empty;
    private Color _lastSampledColor = Colors.Black;
    private HwndSource? _hwndSource;

    public CaptureOverlayOutcome Outcome { get; private set; } = CaptureOverlayOutcome.Cancelled;
    public Int32Rect SelectedPhysicalRect { get; private set; } = Int32Rect.Empty;
    public string? PickedHexColor { get; private set; }

    public CaptureOverlayWindow(
        CapturedDesktop desktop,
        bool showMagnifier,
        bool autoDetectWindows = true,
        HotkeyBinding? colorPickHotkey = null)
    {
        InitializeComponent();
        _desktop = desktop;
        _showMagnifier = showMagnifier;
        _autoDetectWindows = autoDetectWindows;
        _colorPickHotkey = colorPickHotkey?.Clone() ?? HotkeyBinding.DefaultColorPick;
        _colorPickKeyDisplay = _colorPickHotkey.ToDisplayString();

        TopHintText.Text = _autoDetectWindows
            ? $"左键单击窗口或拖动框选直接复制 · 右键拖动框选进入编辑（按 {_colorPickKeyDisplay} 取色）"
            : $"左键拖动框选即复制 · 右键拖动框选进入编辑（按 {_colorPickKeyDisplay} 取色）";
        MagnifierColorHintText.Text = $"按 {_colorPickKeyDisplay} 复制色值";

        DesktopImage.Source = desktop.FullImage;

        SourceInitialized += OnSourceInitialized;
        PreviewMouseDown += OnWindowPreviewMouseDown;
        Loaded += OnWindowLoaded;
        Closed += OnWindowClosed;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(WndProc);

        PositionAcrossVirtualDesktop(hwnd);
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        PositionAcrossVirtualDesktop(hwnd);
        Win32Interop.SetForegroundWindow(hwnd);
        Activate();
        Focus();
        Keyboard.Focus(this);

        UpdateScrim(Rect.Empty);
        PositionHintPill();

        // Sync initial cursor position so window detection, crosshairs & magnifier show immediately
        if (Win32Interop.GetCursorPos(out var pt))
        {
            var localPoint = PhysicalToCanvasPoint(pt.X, pt.Y);
            _currentLogical = localPoint;
            UpdateHoverState(localPoint);
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _hwndSource?.RemoveHook(WndProc);
    }

    private void PositionAcrossVirtualDesktop(IntPtr hwnd)
    {
        Win32Interop.SetWindowPos(
            hwnd,
            Win32Interop.HWND_TOPMOST,
            _desktop.VirtualLeft,
            _desktop.VirtualTop,
            _desktop.PhysicalWidth,
            _desktop.PhysicalHeight,
            Win32Interop.SWP_SHOWWINDOW);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // Prevent Windows from shrinking the multi-monitor spanning overlay when DPI messages arrive
        if (msg == Win32Interop.WM_DPICHANGED)
        {
            handled = true;
            return IntPtr.Zero;
        }

        return IntPtr.Zero;
    }

    private void PositionHintPill()
    {
        HintPill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double pillW = HintPill.DesiredSize.Width;

        // Place near top-center of the monitor where the cursor currently resides
        var workArea = Win32Interop.GetMonitorWorkAreaAtCursor();
        var topLeft = PhysicalToCanvasPoint(workArea.Left, workArea.Top);
        var bottomRight = PhysicalToCanvasPoint(workArea.Right, workArea.Bottom);

        double monitorCenterX = (topLeft.X + bottomRight.X) / 2.0;
        double left = Math.Clamp(monitorCenterX - pillW / 2.0, 16, Math.Max(16, OverlayCanvas.ActualWidth - pillW - 16));
        double top = topLeft.Y + 24;

        Canvas.SetLeft(HintPill, left);
        Canvas.SetTop(HintPill, top);
    }

    private Point PhysicalToCanvasPoint(int physicalScreenX, int physicalScreenY)
    {
        double canvasW = OverlayCanvas.ActualWidth;
        double canvasH = OverlayCanvas.ActualHeight;
        if (canvasW <= 0 || canvasH <= 0)
            return new Point(0, 0);

        double relX = (physicalScreenX - _desktop.VirtualLeft) / (double)_desktop.PhysicalWidth;
        double relY = (physicalScreenY - _desktop.VirtualTop) / (double)_desktop.PhysicalHeight;
        return new Point(relX * canvasW, relY * canvasH);
    }

    private (int px, int py) CanvasToPhysicalPixel(Point canvasPt)
    {
        double canvasW = OverlayCanvas.ActualWidth;
        double canvasH = OverlayCanvas.ActualHeight;
        if (canvasW <= 0 || canvasH <= 0)
            return (0, 0);

        int px = (int)Math.Round(canvasPt.X * (_desktop.PhysicalWidth / canvasW));
        int py = (int)Math.Round(canvasPt.Y * (_desktop.PhysicalHeight / canvasH));
        return (
            Math.Clamp(px, 0, _desktop.PhysicalWidth - 1),
            Math.Clamp(py, 0, _desktop.PhysicalHeight - 1));
    }

    private void OnWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_activeDragButton is null &&
            e.ChangedButton is MouseButton.XButton1 or MouseButton.XButton2 &&
            _colorPickHotkey.Matches(Keyboard.Modifiers, e.ChangedButton))
        {
            var (px, py) = CanvasToPhysicalPixel(_currentLogical);
            var sampled = _desktop.SamplePixel(px, py);
            PickedHexColor = $"#{sampled.R:X2}{sampled.G:X2}{sampled.B:X2}";
            Outcome = CaptureOverlayOutcome.ColorPicked;
            e.Handled = true;
            Close();
        }
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Handled) return;
        Key pressedKey = e.Key == Key.System ? e.SystemKey : e.Key;

        if (pressedKey == Key.Escape)
        {
            Outcome = CaptureOverlayOutcome.Cancelled;
            e.Handled = true;
            Close();
        }
        else if (_activeDragButton is null && _colorPickHotkey.Matches(Keyboard.Modifiers, pressedKey))
        {
            var (px, py) = CanvasToPhysicalPixel(_currentLogical);
            var sampled = _desktop.SamplePixel(px, py);
            PickedHexColor = $"#{sampled.R:X2}{sampled.G:X2}{sampled.B:X2}";
            Outcome = CaptureOverlayOutcome.ColorPicked;
            e.Handled = true;
            Close();
        }
    }

    private void OnOverlayMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_activeDragButton == MouseButton.Left)
        {
            _activeDragButton = null;
            ReleaseMouseCapture();
            Outcome = CaptureOverlayOutcome.Cancelled;
            e.Handled = true;
            Close();
            return;
        }

        if (_activeDragButton is not null)
            return;

        _dragStartLogical = e.GetPosition(OverlayCanvas);
        _currentLogical = _dragStartLogical;
        _activeDragButton = MouseButton.Right;
        _hasDraggedThreshold = false;
        _hoveredRectAtPress = Int32Rect.Empty;

        CaptureMouse();
        e.Handled = true;
    }

    private void OnOverlayMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_activeDragButton != MouseButton.Right) return;

        _currentLogical = e.GetPosition(OverlayCanvas);
        _activeDragButton = null;
        ReleaseMouseCapture();
        e.Handled = true;

        if (_hasDraggedThreshold)
        {
            var physicalRect = CaptureGeometry.MapSelectionToPhysicalRect(
                _dragStartLogical,
                _currentLogical,
                OverlayCanvas.ActualWidth,
                OverlayCanvas.ActualHeight,
                _desktop.PhysicalWidth,
                _desktop.PhysicalHeight);

            if (physicalRect.Width >= MinSelectionPixels && physicalRect.Height >= MinSelectionPixels)
            {
                SelectedPhysicalRect = physicalRect;
                Outcome = CaptureOverlayOutcome.EditRegionSelected;
                Close();
                return;
            }

            // Tiny accidental right-drag: reset cleanly
            _hasDraggedThreshold = false;
            HintPill.Visibility = Visibility.Visible;
            UpdateHoverState(_currentLogical);
            return;
        }

        // Stationary right-click cancels capture as expected
        Outcome = CaptureOverlayOutcome.Cancelled;
        Close();
    }

    private void OnOverlayMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_activeDragButton is not null) return;

        _dragStartLogical = e.GetPosition(OverlayCanvas);
        _currentLogical = _dragStartLogical;
        _activeDragButton = MouseButton.Left;
        _hasDraggedThreshold = false;
        _hoveredRectAtPress = _hoveredWindowPhysicalRect;

        CaptureMouse();
    }

    private void OnOverlayMouseMove(object sender, MouseEventArgs e)
    {
        _currentLogical = e.GetPosition(OverlayCanvas);

        if (_activeDragButton is not null)
        {
            if (!_hasDraggedThreshold)
            {
                double dx = Math.Abs(_currentLogical.X - _dragStartLogical.X);
                double dy = Math.Abs(_currentLogical.Y - _dragStartLogical.Y);
                if (dx >= MinSelectionPixels || dy >= MinSelectionPixels)
                {
                    _hasDraggedThreshold = true;
                    _hoveredWindowPhysicalRect = Int32Rect.Empty;
                    _hoveredRectAtPress = Int32Rect.Empty;
                    HintPill.Visibility = Visibility.Collapsed;
                    GuideHorizontal.Visibility = Visibility.Collapsed;
                    GuideVertical.Visibility = Visibility.Collapsed;
                }
            }

            if (_hasDraggedThreshold)
            {
                UpdateDragSelectionVisuals();
            }

            UpdateMagnifier(_currentLogical);
        }
        else
        {
            UpdateHoverState(_currentLogical);
        }
    }

    private void OnOverlayMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_activeDragButton != MouseButton.Left) return;

        _currentLogical = e.GetPosition(OverlayCanvas);
        _activeDragButton = null;
        ReleaseMouseCapture();

        if (_hasDraggedThreshold)
        {
            var physicalRect = CaptureGeometry.MapSelectionToPhysicalRect(
                _dragStartLogical,
                _currentLogical,
                OverlayCanvas.ActualWidth,
                OverlayCanvas.ActualHeight,
                _desktop.PhysicalWidth,
                _desktop.PhysicalHeight);

            if (physicalRect.Width >= MinSelectionPixels && physicalRect.Height >= MinSelectionPixels)
            {
                SelectedPhysicalRect = physicalRect;
                Outcome = CaptureOverlayOutcome.RegionSelected;
                Close();
                return;
            }
        }
        else if (!_hoveredRectAtPress.IsEmpty &&
                 _hoveredRectAtPress.Width >= MinSelectionPixels &&
                 _hoveredRectAtPress.Height >= MinSelectionPixels)
        {
            // One-click capture of the automatically framed window
            SelectedPhysicalRect = _hoveredRectAtPress;
            Outcome = CaptureOverlayOutcome.RegionSelected;
            Close();
            return;
        }

        // Accidental tiny click on empty desktop: reset cleanly
        _hasDraggedThreshold = false;
        HintPill.Visibility = Visibility.Visible;
        UpdateHoverState(_currentLogical);
    }

    private void UpdateHoverState(Point pt)
    {
        double w = OverlayCanvas.ActualWidth;
        double h = OverlayCanvas.ActualHeight;
        if (w <= 0 || h <= 0) return;

        if (_autoDetectWindows)
        {
            var (px, py) = CanvasToPhysicalPixel(pt);
            _hoveredWindowPhysicalRect = CaptureGeometry.FindWindowAtPoint(
                _desktop.WindowsInZOrder, px, py, WindowEdgeSnapPixels);
        }
        else
        {
            _hoveredWindowPhysicalRect = Int32Rect.Empty;
        }

        if (!_hoveredWindowPhysicalRect.IsEmpty)
        {
            GuideHorizontal.Visibility = Visibility.Collapsed;
            GuideVertical.Visibility = Visibility.Collapsed;

            var logicalRect = PhysicalRectToCanvasRect(_hoveredWindowPhysicalRect);
            ShowSelectionFrame(
                logicalRect,
                _hoveredWindowPhysicalRect,
                " · 左键单击截取 / 右键拖动编辑",
                showCorners: false);
        }
        else
        {
            HideSelectionVisuals();

            GuideHorizontal.X1 = 0;
            GuideHorizontal.X2 = w;
            GuideHorizontal.Y1 = pt.Y;
            GuideHorizontal.Y2 = pt.Y;
            GuideHorizontal.Visibility = Visibility.Visible;

            GuideVertical.X1 = pt.X;
            GuideVertical.X2 = pt.X;
            GuideVertical.Y1 = 0;
            GuideVertical.Y2 = h;
            GuideVertical.Visibility = Visibility.Visible;
        }

        UpdateMagnifier(pt);
    }

    private Rect PhysicalRectToCanvasRect(Int32Rect physRect)
    {
        double canvasW = OverlayCanvas.ActualWidth;
        double canvasH = OverlayCanvas.ActualHeight;
        if (canvasW <= 0 || canvasH <= 0 || _desktop.PhysicalWidth <= 0 || _desktop.PhysicalHeight <= 0)
            return Rect.Empty;

        double scaleX = canvasW / _desktop.PhysicalWidth;
        double scaleY = canvasH / _desktop.PhysicalHeight;
        return new Rect(
            physRect.X * scaleX,
            physRect.Y * scaleY,
            physRect.Width * scaleX,
            physRect.Height * scaleY);
    }

    private void UpdateDragSelectionVisuals()
    {
        double left = Math.Min(_dragStartLogical.X, _currentLogical.X);
        double top = Math.Min(_dragStartLogical.Y, _currentLogical.Y);
        double width = Math.Abs(_currentLogical.X - _dragStartLogical.X);
        double height = Math.Abs(_currentLogical.Y - _dragStartLogical.Y);

        var physRect = CaptureGeometry.MapSelectionToPhysicalRect(
            _dragStartLogical,
            _currentLogical,
            OverlayCanvas.ActualWidth,
            OverlayCanvas.ActualHeight,
            _desktop.PhysicalWidth,
            _desktop.PhysicalHeight);

        bool willEdit = _activeDragButton == MouseButton.Right;
        ShowSelectionFrame(
            new Rect(left, top, width, height),
            physRect,
            willEdit ? " · 松开进入编辑" : " · 松开即复制",
            showCorners: true);
    }

    private void ShowSelectionFrame(Rect logicalRect, Int32Rect physRect, string actionHint, bool showCorners)
    {
        UpdateScrim(logicalRect);

        if (logicalRect.IsEmpty || logicalRect.Width < 1 || logicalRect.Height < 1)
        {
            SelectionOuterFrame.Visibility = Visibility.Collapsed;
            SetCornersVisibility(Visibility.Collapsed);
            DimensionPill.Visibility = Visibility.Collapsed;
            return;
        }

        double left = logicalRect.Left;
        double top = logicalRect.Top;
        double width = logicalRect.Width;
        double height = logicalRect.Height;

        // Frame slightly expanded by 2px (clamped cleanly inside screen edges)
        double frameLeft = Math.Max(0, left - 2);
        double frameTop = Math.Max(0, top - 2);
        double frameRight = Math.Min(OverlayCanvas.ActualWidth, left + width + 2);
        double frameBottom = Math.Min(OverlayCanvas.ActualHeight, top + height + 2);

        Canvas.SetLeft(SelectionOuterFrame, frameLeft);
        Canvas.SetTop(SelectionOuterFrame, frameTop);
        SelectionOuterFrame.Width = Math.Max(1, frameRight - frameLeft);
        SelectionOuterFrame.Height = Math.Max(1, frameBottom - frameTop);
        SelectionOuterFrame.Visibility = Visibility.Visible;

        if (showCorners && width >= 16 && height >= 16)
        {
            SetCornerPos(CornerTL, left - 4, top - 4);
            SetCornerPos(CornerTR, left + width - 4, top - 4);
            SetCornerPos(CornerBL, left - 4, top + height - 4);
            SetCornerPos(CornerBR, left + width - 4, top + height - 4);
            SetCornersVisibility(Visibility.Visible);
        }
        else
        {
            SetCornersVisibility(Visibility.Collapsed);
        }

        DimensionText.Text = $"{physRect.Width} × {physRect.Height} px";
        DimensionActionHint.Text = actionHint;
        DimensionPill.Visibility = Visibility.Visible;
        DimensionPill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        double pillW = DimensionPill.DesiredSize.Width;
        double pillH = DimensionPill.DesiredSize.Height;

        double pillX = Math.Clamp(left, 8, Math.Max(8, OverlayCanvas.ActualWidth - pillW - 8));
        double pillY = top - pillH - 10;
        if (pillY < 8)
        {
            pillY = top + 10;
        }

        Canvas.SetLeft(DimensionPill, pillX);
        Canvas.SetTop(DimensionPill, pillY);
    }

    private void HideSelectionVisuals()
    {
        UpdateScrim(Rect.Empty);
        SelectionOuterFrame.Visibility = Visibility.Collapsed;
        SetCornersVisibility(Visibility.Collapsed);
        DimensionPill.Visibility = Visibility.Collapsed;
    }

    private void SetCornersVisibility(Visibility vis)
    {
        CornerTL.Visibility = vis;
        CornerTR.Visibility = vis;
        CornerBL.Visibility = vis;
        CornerBR.Visibility = vis;
    }

    private static void SetCornerPos(UIElement el, double x, double y)
    {
        Canvas.SetLeft(el, x);
        Canvas.SetTop(el, y);
    }

    private void UpdateScrim(Rect cutout)
    {
        double w = OverlayCanvas.ActualWidth;
        double h = OverlayCanvas.ActualHeight;
        if (w <= 0 || h <= 0) return;

        var full = new RectangleGeometry(new Rect(0, 0, w, h));
        if (cutout.IsEmpty || cutout.Width < 1 || cutout.Height < 1)
        {
            ScrimPath.Data = full;
            return;
        }

        var hole = new RectangleGeometry(cutout);
        ScrimPath.Data = new CombinedGeometry(GeometryCombineMode.Exclude, full, hole);
    }

    private void UpdateMagnifier(Point canvasPt)
    {
        if (!_showMagnifier)
        {
            MagnifierCard.Visibility = Visibility.Collapsed;
            return;
        }

        var (px, py) = CanvasToPhysicalPixel(canvasPt);
        int sampleW = MagnifierSampleHalfWidth * 2 + 1;
        int sampleH = MagnifierSampleHalfHeight * 2 + 1;

        int cropX = Math.Clamp(px - MagnifierSampleHalfWidth, 0, Math.Max(0, _desktop.PhysicalWidth - sampleW));
        int cropY = Math.Clamp(py - MagnifierSampleHalfHeight, 0, Math.Max(0, _desktop.PhysicalHeight - sampleH));
        int actualW = Math.Min(sampleW, _desktop.PhysicalWidth - cropX);
        int actualH = Math.Min(sampleH, _desktop.PhysicalHeight - cropY);

        if (actualW > 0 && actualH > 0)
        {
            MagnifierImage.Source = new CroppedBitmap(_desktop.FullImage, new Int32Rect(cropX, cropY, actualW, actualH));
        }

        _lastSampledColor = _desktop.SamplePixel(px, py);
        ColorSwatch.Background = new SolidColorBrush(_lastSampledColor);
        MagnifierHexText.Text = $"#{_lastSampledColor.R:X2}{_lastSampledColor.G:X2}{_lastSampledColor.B:X2}";
        MagnifierPosText.Text = $"{px}, {py}";
        MagnifierRgbText.Text = $"RGB({_lastSampledColor.R}, {_lastSampledColor.G}, {_lastSampledColor.B})";
        MagnifierColorHintPill.Visibility = _hasDraggedThreshold ? Visibility.Collapsed : Visibility.Visible;

        MagnifierCard.Visibility = Visibility.Visible;
        MagnifierCard.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double cardW = MagnifierCard.DesiredSize.Width;
        double cardH = MagnifierCard.DesiredSize.Height;

        const double offset = 22;
        double x = canvasPt.X + offset;
        double y = canvasPt.Y + offset;

        if (x + cardW + 12 > OverlayCanvas.ActualWidth)
            x = canvasPt.X - cardW - offset;
        if (y + cardH + 12 > OverlayCanvas.ActualHeight)
            y = canvasPt.Y - cardH - offset;

        x = Math.Clamp(x, 8, Math.Max(8, OverlayCanvas.ActualWidth - cardW - 8));
        y = Math.Clamp(y, 8, Math.Max(8, OverlayCanvas.ActualHeight - cardH - 8));

        Canvas.SetLeft(MagnifierCard, x);
        Canvas.SetTop(MagnifierCard, y);
    }
}
