using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WinFormsClipboard = System.Windows.Forms.Clipboard;
using WinFormsDataObject = System.Windows.Forms.DataObject;

namespace SnapM3.Services;

public sealed class ClipboardService
{
    /// <summary>
    /// Copies a BitmapSource to the Windows clipboard in both universal Bitmap/DIB format
    /// and lossless PNG stream format, with automatic retry when clipboard is briefly locked.
    /// </summary>
    public bool TryCopyImage(BitmapSource image, out string? errorMessage)
    {
        errorMessage = null;
        try
        {
            using var gdiBitmap = ConvertToGdiBitmap(image);
            using var pngStream = EncodePngStream(image);

            var dataObject = new WinFormsDataObject();
            dataObject.SetImage(gdiBitmap);
            dataObject.SetData("PNG", false, pngStream);

            // copy: true flushes clipboard data immediately so it outlives the streams/bitmap
            WinFormsClipboard.SetDataObject(dataObject, copy: true, retryTimes: 10, retryDelay: 30);
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"写入剪贴板失败: {ex.Message}";
            return false;
        }
    }

    public bool TryCopyText(string text)
    {
        try
        {
            WinFormsClipboard.SetDataObject(text, copy: true, retryTimes: 6, retryDelay: 25);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static Bitmap ConvertToGdiBitmap(BitmapSource source)
    {
        BitmapSource bgr = source.Format == PixelFormats.Bgr32
            ? source
            : new FormatConvertedBitmap(source, PixelFormats.Bgr32, null, 0);

        int width = bgr.PixelWidth;
        int height = bgr.PixelHeight;
        int stride = width * 4;
        var pixels = new byte[stride * height];
        bgr.CopyPixels(pixels, stride, 0);

        var bitmap = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
        var bmpData = bitmap.LockBits(
            new Rectangle(0, 0, width, height),
            ImageLockMode.WriteOnly,
            System.Drawing.Imaging.PixelFormat.Format24bppRgb);

        try
        {
            int dstStride = bmpData.Stride;
            var dstBytes = new byte[dstStride * height];

            for (int y = 0; y < height; y++)
            {
                int srcRow = y * stride;
                int dstRow = y * dstStride;
                for (int x = 0; x < width; x++)
                {
                    int s = srcRow + x * 4;
                    int d = dstRow + x * 3;
                    dstBytes[d] = pixels[s];         // B
                    dstBytes[d + 1] = pixels[s + 1]; // G
                    dstBytes[d + 2] = pixels[s + 2]; // R
                }
            }

            Marshal.Copy(dstBytes, 0, bmpData.Scan0, dstBytes.Length);
        }
        finally
        {
            bitmap.UnlockBits(bmpData);
        }

        return bitmap;
    }

    private static MemoryStream EncodePngStream(BitmapSource source)
    {
        var ms = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        encoder.Save(ms);
        ms.Position = 0;
        return ms;
    }
}
