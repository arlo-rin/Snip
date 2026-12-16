using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Snip.Native;

namespace Snip.Views;

public partial class TrayMenuWindow : Window
{
    private const double ShadowMargin = 14.0;

    private readonly Win32Interop.POINT _cursorPhysicalPt;
    private readonly Action _onCapture;
    private readonly Action? _onEditLatest;
    private readonly Action _onOpenMain;
    private readonly Action _onExit;
    private bool _isClosing;

    public TrayMenuWindow(
        Win32Interop.POINT cursorPhysicalPt,
        string hotkeyDisplay,
        Action onCapture,
        Action onOpenMain,
        Action onExit,
        Action? onEditLatest = null)
    {
        InitializeComponent();

        Left = -20000;
        Top = -20000;
        _cursorPhysicalPt = cursorPhysicalPt;
        _onCapture = onCapture;
        _onEditLatest = onEditLatest;
        _onOpenMain = onOpenMain;
        _onExit = onExit;

        if (_onEditLatest is not null)
        {
            EditLatestButton.Visibility = Visibility.Visible;
        }

        if (string.IsNullOrWhiteSpace(hotkeyDisplay))
        {
            HotkeyBadge.Visibility = Visibility.Collapsed;
        }
        else
        {
            HotkeyText.Text = hotkeyDisplay;
        }

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        Win32Interop.MakeToolWindow(hwnd);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        PositionNearCursor();

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            Win32Interop.SetForegroundWindow(hwnd);
        }
        Activate();
        Focus();

        MenuCard.Opacity = 0;
        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        var slideUp = new DoubleAnimation(5, 0, TimeSpan.FromMilliseconds(135))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        MenuCard.BeginAnimation(OpacityProperty, fadeIn);
        MenuSlideTransform.BeginAnimation(TranslateTransform.YProperty, slideUp);
    }

    private void PositionNearCursor()
    {
        var monitor = Win32Interop.GetMonitorBoundsAtCursor();
        var hwnd = new WindowInteropHelper(this).Handle;
        var source = PresentationSource.FromVisual(this);
        double scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

        int physW = (int)Math.Round(ActualWidth * scaleX);
        int physH = (int)Math.Round(ActualHeight * scaleY);
        int physShadowX = (int)Math.Round(ShadowMargin * scaleX);
        int physShadowY = (int)Math.Round(ShadowMargin * scaleY);
        int physCardW = physW - physShadowX * 2;
        int physCardH = physH - physShadowY * 2;
        int gap = (int)Math.Round(6 * scaleX);

        // Place menu card above cursor when cursor is in the lower half of the monitor (standard bottom taskbar)
        int midY = (monitor.Top + monitor.Bottom) / 2;
        int cardY = _cursorPhysicalPt.Y >= midY
            ? _cursorPhysicalPt.Y - physCardH - gap
            : _cursorPhysicalPt.Y + gap;

        // Place menu card cleanly above/left or right of cursor inside monitor bounds
        int cardX = _cursorPhysicalPt.X + physCardW + gap <= monitor.Right
            ? _cursorPhysicalPt.X
            : _cursorPhysicalPt.X - physCardW;

        cardX = Math.Clamp(cardX, monitor.Left + gap, Math.Max(monitor.Left + gap, monitor.Right - physCardW - gap));
        cardY = Math.Clamp(cardY, monitor.Top + gap, Math.Max(monitor.Top + gap, monitor.Bottom - physCardH - gap));

        int windowX = cardX - physShadowX;
        int windowY = cardY - physShadowY;

        if (hwnd != IntPtr.Zero)
        {
            Win32Interop.SetWindowPos(
                hwnd,
                Win32Interop.HWND_TOPMOST,
                windowX,
                windowY,
                0,
                0,
                Win32Interop.SWP_NOSIZE);
        }
        else
        {
            Left = windowX / scaleX;
            Top = windowY / scaleY;
        }
    }

    public void DismissImmediately()
    {
        if (_isClosing) return;
        _isClosing = true;
        Hide();
        Close();
    }

    private void OnMenuDeactivated(object? sender, EventArgs e)
    {
        DismissImmediately();
    }

    private void OnMenuPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DismissImmediately();
        }
    }

    private void OnCaptureClick(object sender, RoutedEventArgs e)
    {
        DismissImmediately();
        // Wait briefly so desktop screenshot won't catch closing layered window shadow
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            _onCapture();
        };
        timer.Start();
    }

    private void OnEditLatestClick(object sender, RoutedEventArgs e)
    {
        DismissImmediately();
        _onEditLatest?.Invoke();
    }

    private void OnOpenMainClick(object sender, RoutedEventArgs e)
    {
        DismissImmediately();
        _onOpenMain();
    }

    private void OnExitClick(object sender, RoutedEventArgs e)
    {
        DismissImmediately();
        _onExit();
    }
}
