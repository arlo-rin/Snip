using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace Snip.Services;

public sealed record OcrLanguageOption(string LanguageTag, string DisplayName)
{
    public override string ToString() => DisplayName;
}

public sealed record OcrWordInfo(string Text, Rect Bounds);

public sealed record OcrLineInfo(string Text, Rect Bounds, IReadOnlyList<OcrWordInfo> Words);

public sealed record OcrRecognitionResult(
    bool Success,
    string Text,
    IReadOnlyList<OcrLineInfo> Lines,
    string LanguageDisplayName,
    double? TextAngle,
    string? ErrorMessage = null);

public sealed class OcrService
{
    public const string AutoLanguageTag = "auto";

    public IReadOnlyList<OcrLanguageOption> GetAvailableLanguages()
    {
        var list = new List<OcrLanguageOption>
        {
            new(AutoLanguageTag, "自动语言")
        };

        try
        {
            foreach (var lang in OcrEngine.AvailableRecognizerLanguages)
            {
                list.Add(new OcrLanguageOption(lang.LanguageTag, lang.DisplayName));
            }
        }
        catch
        {
            // Ignore WinRT query errors on unsupported environments
        }

        return list;
    }

    public async Task<OcrRecognitionResult> RecognizeAsync(
        BitmapSource image,
        string languageTag = AutoLanguageTag,
        CancellationToken cancellationToken = default)
    {
        if (image is null || image.PixelWidth <= 0 || image.PixelHeight <= 0)
        {
            return new OcrRecognitionResult(false, string.Empty, Array.Empty<OcrLineInfo>(), string.Empty, null, "无效的图片尺寸。");
        }

        // Freeze or clone pixels on caller thread before offloading to worker thread
        var prepared = PreparePixelBuffer(image);
        cancellationToken.ThrowIfCancellationRequested();

        return await Task.Run(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var (engine, langDisplay, initError) = CreateEngine(languageTag);
            if (engine is null)
            {
                return new OcrRecognitionResult(false, string.Empty, Array.Empty<OcrLineInfo>(), string.Empty, null, initError);
            }

            using var softwareBitmap = SoftwareBitmap.CreateCopyFromBuffer(
                prepared.Pixels.AsBuffer(),
                BitmapPixelFormat.Bgra8,
                prepared.Width,
                prepared.Height,
                BitmapAlphaMode.Premultiplied);

            var rawResult = await engine.RecognizeAsync(softwareBitmap).AsTask(cancellationToken);
            if (rawResult is null)
            {
                return new OcrRecognitionResult(false, string.Empty, Array.Empty<OcrLineInfo>(), langDisplay, null, "OCR 识别返回空结果。");
            }

            double invScale = 1.0 / prepared.Scale;
            var lines = new List<OcrLineInfo>(rawResult.Lines.Count);
            var textBuilder = new StringBuilder();

            foreach (var rawLine in rawResult.Lines)
            {
                var wordInfos = new List<OcrWordInfo>(rawLine.Words.Count);
                Rect lineRect = Rect.Empty;

                foreach (var word in rawLine.Words)
                {
                    var wr = new Rect(
                        word.BoundingRect.X * invScale,
                        word.BoundingRect.Y * invScale,
                        word.BoundingRect.Width * invScale,
                        word.BoundingRect.Height * invScale);

                    wordInfos.Add(new OcrWordInfo(word.Text, wr));
                    lineRect = lineRect.IsEmpty ? wr : Rect.Union(lineRect, wr);
                }

                string formattedLine = FormatOcrLine(wordInfos, fallbackText: rawLine.Text);
                if (string.IsNullOrWhiteSpace(formattedLine))
                    continue;

                lines.Add(new OcrLineInfo(formattedLine, lineRect.IsEmpty ? new Rect(0, 0, 0, 0) : lineRect, wordInfos));
                if (textBuilder.Length > 0)
                    textBuilder.AppendLine();
                textBuilder.Append(formattedLine);
            }

            return new OcrRecognitionResult(
                true,
                textBuilder.ToString(),
                lines,
                langDisplay,
                rawResult.TextAngle);
        }, cancellationToken);
    }

    private static (OcrEngine? Engine, string DisplayName, string? Error) CreateEngine(string languageTag)
    {
        var available = OcrEngine.AvailableRecognizerLanguages;
        if (available.Count == 0)
        {
            return (null, string.Empty,
                "系统尚未安装任何 Windows OCR 语言包。请在「Windows 设置 → 时间和语言 → 语言和区域」中添加中文或英文语言包后重试。");
        }

        if (!string.IsNullOrWhiteSpace(languageTag) &&
            !string.Equals(languageTag, AutoLanguageTag, StringComparison.OrdinalIgnoreCase))
        {
            var matched = available.FirstOrDefault(l =>
                string.Equals(l.LanguageTag, languageTag, StringComparison.OrdinalIgnoreCase));

            if (matched is not null)
            {
                var specificEngine = OcrEngine.TryCreateFromLanguage(matched);
                if (specificEngine is not null)
                    return (specificEngine, matched.DisplayName, null);
            }
        }

        // Auto selection: prefer user profile languages, then Simplified Chinese / English fallback
        var profileEngine = OcrEngine.TryCreateFromUserProfileLanguages();
        if (profileEngine is not null)
        {
            return (profileEngine, profileEngine.RecognizerLanguage.DisplayName, null);
        }

        var fallbackLang =
            available.FirstOrDefault(l => l.LanguageTag.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase)) ??
            available.FirstOrDefault(l => l.LanguageTag.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) ??
            available.FirstOrDefault(l => l.LanguageTag.StartsWith("en", StringComparison.OrdinalIgnoreCase)) ??
            available[0];

        var fallbackEngine = OcrEngine.TryCreateFromLanguage(fallbackLang);
        if (fallbackEngine is not null)
        {
            return (fallbackEngine, fallbackLang.DisplayName, null);
        }

        return (null, string.Empty, "无法初始化 Windows OCR 引擎。");
    }

    private static (byte[] Pixels, int Width, int Height, double Scale) PreparePixelBuffer(BitmapSource source)
    {
        int origW = source.PixelWidth;
        int origH = source.PixelHeight;
        int maxDim = (int)Math.Max(256, OcrEngine.MaxImageDimension);

        double scale = 1.0;
        if (origW > maxDim || origH > maxDim)
        {
            scale = Math.Min(maxDim / (double)origW, maxDim / (double)origH);
        }
        else if ((origW < 200 || origH < 80) && origW * 2 <= maxDim && origH * 2 <= maxDim)
        {
            // Upscaling tiny UI snippets significantly improves Windows OCR recognition on small fonts
            scale = 2.0;
        }

        BitmapSource working = source;
        if (Math.Abs(scale - 1.0) > 0.001)
        {
            var transformed = new TransformedBitmap(working, new ScaleTransform(scale, scale));
            transformed.Freeze();
            working = transformed;
        }

        if (working.Format != PixelFormats.Pbgra32)
        {
            var converted = new FormatConvertedBitmap(working, PixelFormats.Pbgra32, null, 0);
            converted.Freeze();
            working = converted;
        }

        int width = working.PixelWidth;
        int height = working.PixelHeight;
        int stride = width * 4;
        var pixels = new byte[stride * height];
        working.CopyPixels(pixels, stride, 0);

        return (pixels, width, height, scale);
    }

    /// <summary>
    /// Joins Windows OCR words cleanly: removes spurious spaces inserted between contiguous CJK
    /// characters while preserving spaces between Latin words, numbers, and wide column gaps.
    /// </summary>
    public static string FormatOcrLine(IReadOnlyList<OcrWordInfo> words, string? fallbackText = null)
    {
        if (words.Count == 0)
            return fallbackText?.Trim() ?? string.Empty;

        var sb = new StringBuilder();
        double avgHeight = 0;
        int heightSamples = 0;
        for (int i = 0; i < words.Count; i++)
        {
            if (words[i].Bounds.Height > 0)
            {
                avgHeight += words[i].Bounds.Height;
                heightSamples++;
            }
        }
        double lineHeight = heightSamples > 0 ? avgHeight / heightSamples : 18.0;

        for (int i = 0; i < words.Count; i++)
        {
            string current = words[i].Text;
            if (string.IsNullOrEmpty(current))
                continue;

            if (sb.Length > 0)
            {
                char prevChar = sb[sb.Length - 1];
                char nextChar = current[0];
                double gap = words[i].Bounds.Left - words[i - 1].Bounds.Right;

                bool prevCjk = IsCjkOrCjkPunctuation(prevChar);
                bool nextCjk = IsCjkOrCjkPunctuation(nextChar);

                bool insertSpace;
                if (prevCjk && nextCjk)
                {
                    // Only keep a space between CJK tokens if there is a wide column gap
                    insertSpace = gap > Math.Max(14.0, lineHeight * 0.9);
                }
                else if (prevCjk || nextCjk)
                {
                    // Mixed CJK and Latin/digits: keep space when a visual gap exists
                    insertSpace = gap > Math.Max(3.0, lineHeight * 0.16);
                }
                else
                {
                    insertSpace = true;
                }

                if (insertSpace)
                    sb.Append(' ');
            }

            sb.Append(current);
        }

        return sb.ToString().Trim();
    }

    public static bool IsCjkOrCjkPunctuation(char c)
    {
        return (c >= '\u4E00' && c <= '\u9FFF')   // CJK Unified Ideographs
            || (c >= '\u3400' && c <= '\u4DBF')   // CJK Extension A
            || (c >= '\u3000' && c <= '\u303F')   // CJK Symbols and Punctuation
            || (c >= '\u3040' && c <= '\u30FF')   // Hiragana & Katakana
            || (c >= '\uFF00' && c <= '\uFFEF')   // Halfwidth and Fullwidth Forms
            || (c >= '\uAC00' && c <= '\uD7AF');  // Hangul Syllables
    }
}
