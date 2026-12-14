using System;
using System.Windows.Media.Imaging;

namespace SnapM3.Models;

public sealed class CaptureRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required BitmapSource Image { get; init; }
    public DateTime CapturedAt { get; init; } = DateTime.Now;
    public string? SavedFilePath { get; set; }

    public int PixelWidth => Image.PixelWidth;
    public int PixelHeight => Image.PixelHeight;
    public string DimensionsText => $"{PixelWidth} × {PixelHeight}";
    public string TimeText => CapturedAt.ToString("HH:mm:ss");
}
