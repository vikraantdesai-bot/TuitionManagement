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
            // The default (user profile) engine reads Latin text; a Devanagari engine, when installed,
            // reads Marathi/Hindi books. The Devanagari result wins only on a mostly-Devanagari page.
            Candidate? best = null;
            foreach (var engine in CreateEngines())
            {
                var candidate = await ReadPageAsync(decoder, engine, ct);
                best = best is null ? candidate : Better(best, candidate);
            }

            var lines = OcrWordLayout.BuildLines(best!.Words);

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

    /// <summary>
    /// Phone cameras sometimes drop the orientation tag, leaving the page sideways, and the
    /// engine reads nothing rotated by 90 degrees. Turn the page only when it looks unreadable.
    /// </summary>
    private static async Task<Candidate> ReadPageAsync(BitmapDecoder decoder, OcrEngine engine, CancellationToken ct)
    {
        var best = await RecognizeAsync(decoder, engine, BitmapRotation.None, ct);
        if (Readable(best) >= ReadableWordCount) return best;

        foreach (var rotation in new[] { BitmapRotation.Clockwise90Degrees, BitmapRotation.Clockwise270Degrees })
        {
            var candidate = await RecognizeAsync(decoder, engine, rotation, ct);
            if (Readable(candidate) > Readable(best)) best = candidate;
        }
        return best;
    }

    private static Candidate Better(Candidate current, Candidate devanagariCandidate)
    {
        var devanagari = devanagariCandidate.Words.Sum(word => word.Text.Count(IsDevanagariChar));
        var latin = devanagariCandidate.Words.Sum(word => word.Text.Count(ch => ch is >= 'A' and <= 'Z' or >= 'a' and <= 'z'));
        return devanagari >= 20 && devanagari >= latin ? devanagariCandidate : current;
    }

    private static bool IsDevanagariChar(char ch) => ch is >= 'ऀ' and <= 'ॿ';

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
            .SelectMany((line, index) => line.Words.Select(word => new OcrWordBox(
                word.Text, word.BoundingRect.X, word.BoundingRect.Y,
                word.BoundingRect.Width, word.BoundingRect.Height, index)))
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

    private static List<OcrEngine> CreateEngines()
    {
        var primary = OcrEngine.TryCreateFromUserProfileLanguages();
        if (primary is null)
        {
            foreach (var language in OcrEngine.AvailableRecognizerLanguages)
            {
                primary = OcrEngine.TryCreateFromLanguage(language);
                if (primary is not null) break;
            }
        }
        if (primary is null)
            throw new InvalidOperationException(
            "No OCR language is installed on the server. Add an OCR language in Windows Settings > Time & language.");

        var engines = new List<OcrEngine> { primary };

        // Windows has no Marathi recognizer; the Hindi one reads Devanagari script for both.
        if (!IsDevanagariLanguage(primary.RecognizerLanguage.LanguageTag))
        {
            var devanagari = OcrEngine.AvailableRecognizerLanguages
                .FirstOrDefault(language => IsDevanagariLanguage(language.LanguageTag));
            var engine = devanagari is null ? null : OcrEngine.TryCreateFromLanguage(devanagari);
            if (engine is not null) engines.Add(engine);
        }
        return engines;
    }

    private static bool IsDevanagariLanguage(string tag) =>
        tag.StartsWith("hi", StringComparison.OrdinalIgnoreCase) ||
        tag.StartsWith("mr", StringComparison.OrdinalIgnoreCase) ||
        tag.StartsWith("ne", StringComparison.OrdinalIgnoreCase);
}
