using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Resources;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using Snip.Native;

namespace Snip.Theme;

public static class M3BrandIcon
{
    private const string IconResourceName = "assets/snip.ico";

    private static readonly Uri IconResourceUri =
        new("pack://application:,,,/Snip;component/Assets/Snip.ico", UriKind.Absolute);

    // Kept alive for the process. Destroying these handles clears the shell icons.
    private static Icon? _shellFullIcon;
    private static Icon? _shellTaskbarIcon;

    /// <summary>
    /// Creates a tray icon sized for the current system small-icon metrics from the taskbar icon resource.
    /// </summary>
    public static Icon CreateAppTrayIcon()
    {
        return LoadIcon(IconResourceUri, IconResourceName, SystemInformation.SmallIconSize);
    }

    /// <summary>
    /// Alt+Tab and the window caption use the large icon.
    /// The taskbar button uses the small icon slot.
    /// </summary>
    public static void ApplyShellIcons(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return;

        try
        {
            _shellFullIcon ??= LoadIcon(IconResourceUri, IconResourceName, new System.Drawing.Size(256, 256));
            _shellTaskbarIcon ??= LoadIcon(IconResourceUri, IconResourceName, TaskbarShellSize());

            var fullHandle = _shellFullIcon.Handle;
            var taskbarHandle = _shellTaskbarIcon.Handle;

            Win32Interop.SendMessage(hwnd, Win32Interop.WM_SETICON, (IntPtr)Win32Interop.ICON_BIG, fullHandle);
            Win32Interop.SendMessage(hwnd, Win32Interop.WM_SETICON, (IntPtr)Win32Interop.ICON_SMALL, taskbarHandle);
            Win32Interop.SetClassLongPtr(hwnd, Win32Interop.GCLP_HICON, fullHandle);
            Win32Interop.SetClassLongPtr(hwnd, Win32Interop.GCLP_HICONSM, taskbarHandle);
        }
        catch
        {
            // Leave the icon assigned in XAML if a shell slot cannot be loaded.
        }
    }

    public static Icon CreateDynamicTrayIcon(M3ColorScheme scheme) => CreateAppTrayIcon();

    private static System.Drawing.Size TaskbarShellSize()
    {
        var size = SystemInformation.IconSize;
        if (size.Width < 32 || size.Height < 32)
            return new System.Drawing.Size(32, 32);

        return size;
    }

    private static Icon LoadIcon(Uri packUri, string resourceName, System.Drawing.Size targetSize)
    {
        if (System.Windows.Application.Current is not null)
        {
            try
            {
                var resourceInfo = System.Windows.Application.GetResourceStream(packUri);
                if (resourceInfo?.Stream is not null)
                {
                    using Stream stream = resourceInfo.Stream;
                    return new Icon(stream, targetSize);
                }
            }
            catch
            {
                // Fall back to direct assembly resource stream below
            }
        }

        try
        {
            var manager = new ResourceManager("Snip.g", typeof(M3BrandIcon).Assembly);
            if (manager.GetObject(resourceName, CultureInfo.InvariantCulture) is Stream resourceStream)
            {
                using (resourceStream)
                {
                    return new Icon(resourceStream, targetSize);
                }
            }
        }
        catch
        {
            // Fall back to executable associated icon below
        }

        string? exePath = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
        {
            using var associated = Icon.ExtractAssociatedIcon(exePath);
            if (associated is not null)
                return new Icon(associated, targetSize);
        }

        throw new InvalidOperationException("Unable to load application icon resource.");
    }
}
