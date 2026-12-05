using System.Runtime.InteropServices.WindowsRuntime;
using TuitionManagement.Helpers;
using TuitionManagement.Models;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace TuitionManagement.Api.Services;

/// <summary>
/// OCR for syllabus images uploaded by the mobile app. Uses the OCR language packs that are
/// already installed in Windows, so no cloud service or extra download is involved.
/// </summary>
public static class WindowsImageOcr
{
    private const int TargetWidth = 1500;
    private const int MaxSide = 2600;

    /// <summary>Words long enough to be real text. A sideways page returns almost none of them.</summary>
    private const int ReadableWordCount = 12;

    public static async Task<OcrRecognition> RecognizeAsync(byte[] image, CancellationToken ct)
    {
        var stream = new InMemoryRandomAccessStream();
        try
        {
            using (var writer = new DataWriter(stream))
            {
                writer.WriteBytes(image);
                await writer.StoreAsync().AsTask(ct);
                writer.DetachStream();
            }

            stream.Seek(0);
            var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(ct);
            var engine = CreateEngine();

            // Phone cameras sometimes drop the orientation tag, leaving the page sideways, and the
            // engine reads nothing rotated by 90 degrees. Turn the page only when it looks unreadable.
            var best = await RecognizeAsync(decoder, engine, BitmapRotation.None, ct);
            if (Readable(best) < ReadableWordCount)
            {
                foreach (var rotation in new[] { BitmapRotation.Clockwise90Degrees, BitmapRotation.Clockwise270Degrees })
                {
                    var candidate = await RecognizeAsync(decoder, engine, rotation, ct);
                    if (Readable(candidate) > Readable(best)) best = candidate;
                }
            }

            var lines = OcrWordLayout.BuildLines(best.Words);

            // Word boxes are in the resized image; report sizes of the file the user uploaded.
            var diagnostics = new OcrDiagnostics(
                (int)decoder.PixelWidth, (int)decoder.PixelHeight, lines.Count,
                OcrWordLayout.AverageWordHeight(best.Words) / best.Scale);

            return new OcrRecognition(string.Join("\n", lines), diagnostics);
        }
        finally
        {
            stream.Dispose();
        }
    }

    private static async Task<Candidate> RecognizeAsync(
        BitmapDecoder decoder, OcrEngine engine, BitmapRotation rotation, CancellationToken ct)
    {
        var scale = Scale(decoder.PixelWidth, decoder.PixelHeight);
        var transform = new BitmapTransform
        {
            Rotation = rotation,
            ScaledWidth = (uint)(decoder.PixelWidth * scale),
            ScaledHeight = (uint)(decoder.PixelHeight * scale),
            InterpolationMode = BitmapInterpolationMode.Fant,
        };
        using var bitmap = await decoder.GetSoftwareBitmapAsync(
            decoder.BitmapPixelFormat, decoder.BitmapAlphaMode, transform,
            ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb).AsTask(ct);

        var result = await engine.RecognizeAsync(bitmap).AsTask(ct);
        var words = result.Lines
            .SelectMany(line => line.Words.Select(word => new OcrWordBox(
                word.Text, word.BoundingRect.X, word.BoundingRect.Y,
                word.BoundingRect.Width, word.BoundingRect.Height)))
            .ToList();

        return new Candidate(words, scale);
    }

    private static int Readable(Candidate candidate) =>
        candidate.Words.Count(word => word.Text.Count(char.IsLetterOrDigit) >= 3);

    private sealed record Candidate(List<OcrWordBox> Words, double Scale);

    /// <summary>
    /// Small scans are enlarged because OCR needs roughly 20 px tall glyphs, and phone photos are
    /// shrunk so the server never chews through a full-resolution bitmap per upload.
    /// </summary>
    private static double Scale(uint width, uint height)
    {
        if (width == 0 || height == 0) return 1;
        var maxSide = Math.Max(width, height);
        if (maxSide > MaxSide) return (double)MaxSide / maxSide;

        var factor = Math.Clamp(Math.Ceiling(TargetWidth / (double)width), 1, 4);
        while (factor > 1 && maxSide * factor > MaxSide) factor--;
        return factor;
    }

    private static OcrEngine CreateEngine()
    {
        var engine = OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine is not null) return engine;

        foreach (var language in OcrEngine.AvailableRecognizerLanguages)
        {
            engine = OcrEngine.TryCreateFromLanguage(language);
            if (engine is not null) return engine;
        }

        throw new InvalidOperationException(
            "No OCR language is installed on the server. Add an OCR language in Windows Settings > Time & language.");
    }
}
