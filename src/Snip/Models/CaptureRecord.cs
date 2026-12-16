using System;
using System.ComponentModel;
using System.Windows.Media.Imaging;

namespace Snip.Models;

public sealed class CaptureRecord : INotifyPropertyChanged
{
    private BitmapSource _image = null!;
    private string? _savedFilePath;

    public Guid Id { get; init; } = Guid.NewGuid();

    public required BitmapSource Image
    {
        get => _image;
        set
        {
            if (ReferenceEquals(_image, value)) return;
            _image = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Image)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PixelWidth)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PixelHeight)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DimensionsText)));
        }
    }

    public DateTime CapturedAt { get; init; } = DateTime.Now;

    public string? SavedFilePath
    {
        get => _savedFilePath;
        set
        {
            if (string.Equals(_savedFilePath, value, StringComparison.Ordinal)) return;
            _savedFilePath = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SavedFilePath)));
        }
    }

    public int PixelWidth => Image.PixelWidth;
    public int PixelHeight => Image.PixelHeight;
    public string DimensionsText => $"{PixelWidth} × {PixelHeight}";
    public string TimeText => CapturedAt.ToString("HH:mm:ss");

    public event PropertyChangedEventHandler? PropertyChanged;
}
