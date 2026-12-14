using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SnapM3.Native;

namespace SnapM3.Views;

public partial class ToastNotificationWindow : Window
{
    private readonly DispatcherTimer _dismissTimer;
    private readonly Action? _saveAction;
    private bool _isClosing;

    public ToastNotificationWindow(
        string title,
        string subtitle,
        BitmapSource? thumbnail = null,
        Color? colorSwatch = null,
        Action? onSaveClicked = null)
    {
        InitializeComponent();
        _saveAction = onSaveClicked;

        TitleText.Text = title;
        SubtitleText.Text = subtitle;

        if (thumbnail is not null)
        {
            ThumbnailImage.Source = thumbnail;
            ThumbnailImage.Visibility = Visibility.Visible;
            ColorPreviewFill.Visibility = Visibility.Collapsed;
        }
        else if (colorSwatch.HasValue)
        {
            ThumbnailImage.Visibility = Visibility.Collapsed;
            ColorPreviewFill.Background = new SolidColorBrush(colorSwatch.Value);
            ColorPreviewFill.Visibility = Visibility.Visible;
            PreviewHost.Width = 44;
            PreviewClipRect.Rect = new Rect(0, 0, 44, 44);
        }
        else
        {
            PreviewHost.Visibility = Visibility.Collapsed;
        }

        SaveButton.Visibility = onSaveClicked is not null ? Visibility.Visible : Visibility.Collapsed;

        _dismissTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(2800)
        };
        _dismissTimer.Tick += (_, _) => BeginDismiss();

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        Win32Interop.MakeNonActivatingToolWindow(hwnd);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        PositionInBottomRightOfActiveMonitor();

        // Smooth M3 entrance (slide up + fade in)
        ToastCard.Opacity = 0;
        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        var slideUp = new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        ToastCard.BeginAnimation(OpacityProperty, fadeIn);
        CardSlideTransform.BeginAnimation(TranslateTransform.YProperty, slideUp);
        _dismissTimer.Start();
    }

    private void PositionInBottomRightOfActiveMonitor()
    {
        var workArea = Win32Interop.GetMonitorWorkAreaAtCursor();
        var hwnd = new WindowInteropHelper(this).Handle;
        var source = PresentationSource.FromVisual(this);
        double scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

        int physW = (int)Math.Round(ActualWidth * scaleX);
        int physH = (int)Math.Round(ActualHeight * scaleY);
        int margin = (int)Math.Round(6 * scaleX);

        int targetX = workArea.Right - physW - margin;
        int targetY = workArea.Bottom - physH - margin;

        if (hwnd != IntPtr.Zero)
        {
            Win32Interop.SetWindowPos(
                hwnd,
                Win32Interop.HWND_TOPMOST,
                targetX,
                targetY,
                0,
                0,
                Win32Interop.SWP_NOSIZE | Win32Interop.SWP_NOACTIVATE);
        }
        else
        {
            Left = targetX / scaleX;
            Top = targetY / scaleY;
        }
    }

    private void OnToastMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _dismissTimer.Stop();
    }

    private void OnToastMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isClosing)
        {
            _dismissTimer.Interval = TimeSpan.FromMilliseconds(1600);
            _dismissTimer.Start();
        }
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        _dismissTimer.Stop();
        Close();
        _saveAction?.Invoke();
    }

    private void BeginDismiss()
    {
        if (_isClosing) return;
        _isClosing = true;
        _dismissTimer.Stop();

        var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        fadeOut.Completed += (_, _) => Close();
        ToastCard.BeginAnimation(OpacityProperty, fadeOut);
    }
}
