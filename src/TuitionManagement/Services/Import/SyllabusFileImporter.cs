using Microsoft.Maui.Storage;
using TuitionManagement.Models;
using TuitionManagement.Services.Logging;

namespace TuitionManagement.Services.Import;

public sealed record SyllabusImportResult(
    IReadOnlyList<SyllabusImportChapter> Chapters,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Files);

/// <summary>
/// Extracts chapters and topics from the files picked by the user. Spreadsheets and
/// text-based PDFs are parsed on-device; images and scanned PDF pages are OCR'd with the
/// platform recognizer and then parsed with the same outline rules. Results from every file
/// are merged into one outline before the user confirms the import.
/// </summary>
public sealed class SyllabusFileImporter
{
    private static readonly HashSet<string> SpreadsheetExtensions = new(StringComparer.OrdinalIgnoreCase) { ".xlsx", ".xls", ".csv" };
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".bmp", ".webp", ".tif", ".tiff", ".gif" };

    /// <summary>Used when the picked file's name carries no usable extension.</summary>
    private static readonly Dictionary<string, string> MimeExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["application/pdf"] = ".pdf",
        ["text/csv"] = ".csv",
        ["text/comma-separated-values"] = ".csv",
        ["application/vnd.ms-excel"] = ".xls",
        ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] = ".xlsx",
        ["image/jpeg"] = ".jpg",
        ["image/pjpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/bmp"] = ".bmp",
        ["image/gif"] = ".gif",
        ["image/webp"] = ".webp",
        ["image/tiff"] = ".tif",
    };

    private readonly ITextRecognizer _ocr;
    private readonly IPdfPageRenderer _pdfPages;

    public SyllabusFileImporter(ITextRecognizer ocr, IPdfPageRenderer pdfPages)
    {
        _ocr = ocr;
        _pdfPages = pdfPages;
    }

    public async Task<SyllabusImportResult> ExtractAsync(IReadOnlyList<FileResult> files, CancellationToken ct = default)
    {
        var chapters = new List<SyllabusImportChapter>();
        var warnings = new List<string>();

        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            var extension = ResolveExtension(file);
            try
            {
                if (SpreadsheetExtensions.Contains(extension))
                {
                    var path = await CopyToCacheAsync(file, extension, ct);
                    try { chapters.AddRange(SyllabusSpreadsheetReader.Read(path, extension)); }
                    finally { TryDelete(path); }
                }
                else if (extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    await ReadPdfAsync(file, chapters, warnings, ct);
                }
                else if (ImageExtensions.Contains(extension))
                {
                    await ReadImageAsync(file, chapters, warnings, ct);
                }
                else
                {
                    var detected = string.IsNullOrEmpty(extension) ? file.ContentType ?? "unknown type" : extension;
                    warnings.Add($"{file.FileName}: unsupported file type ({detected}). " +
                                 "Use Excel, CSV, PDF or a JPG/PNG photo or scan.");
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn(nameof(SyllabusFileImporter), $"Import of {file.FileName} failed: {ex.Message}");
                warnings.Add($"{file.FileName}: {ex.Message}");
            }
        }

        return new SyllabusImportResult(
            SyllabusOutlineParser.Merge(chapters),
            warnings,
            files.Select(file => file.FileName).ToList());
    }

    private async Task ReadPdfAsync(FileResult file, List<SyllabusImportChapter> chapters, List<string> warnings, CancellationToken ct)
    {
        var path = await CopyToCacheAsync(file, ".pdf", ct);
        try
        {
            var pageTexts = SyllabusPdfReader.ReadPages(path);
            if (pageTexts.Count == 0)
            {
                warnings.Add($"{file.FileName}: the PDF has no pages.");
                return;
            }

            for (var page = 0; page < pageTexts.Count; page++)
            {
                ct.ThrowIfCancellationRequested();
                if (SyllabusPdfReader.HasUsableText(pageTexts[page]))
                {
                    chapters.AddRange(SyllabusOutlineParser.Parse(pageTexts[page]));
                    continue;
                }

                try
                {
                    var image = await _pdfPages.RenderPageAsync(path, page, ct);
                    var recognition = await _ocr.RecognizeAsync(image, $"{file.FileName} page {page + 1}", ct);
                    WarnIfUnreadable($"{file.FileName}, page {page + 1}", recognition.Diagnostics, warnings);
                    var parsed = SyllabusOutlineParser.Parse(recognition.Text);
                    if (parsed.Count == 0)
                        warnings.Add($"{file.FileName}, page {page + 1}: no chapters or topics were recognized.");
                    chapters.AddRange(parsed);
                }
                catch (Exception ex)
                {
                    warnings.Add($"{file.FileName}, page {page + 1}: scanned page could not be read ({ex.Message}).");
                }
            }
        }
        finally
        {
            TryDelete(path);
        }
    }

    private async Task ReadImageAsync(FileResult file, List<SyllabusImportChapter> chapters, List<string> warnings, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await using (var source = await file.OpenReadAsync())
            await source.CopyToAsync(buffer, ct);

        var recognition = await _ocr.RecognizeAsync(buffer.ToArray(), file.FileName, ct);
        WarnIfUnreadable(file.FileName, recognition.Diagnostics, warnings);
        var parsed = SyllabusOutlineParser.Parse(recognition.Text);
        if (parsed.Count == 0)
        {
            warnings.Add($"{file.FileName}: no chapters or topics were recognized in the image.");
            return;
        }
        chapters.AddRange(parsed);
    }

    /// <summary>
    /// Thumbnail-sized scans produce almost no usable text, and the reason is invisible unless
    /// it is said out loud — the page looks fine to the user.
    /// </summary>
    private static void WarnIfUnreadable(string source, OcrDiagnostics diagnostics, List<string> warnings)
    {
        if (!diagnostics.IsLowResolution) return;
        warnings.Add($"{source}: the letters in this image are only about {diagnostics.AverageWordHeight:0} px high " +
                     $"({diagnostics.ImageWidth}×{diagnostics.ImageHeight}), which is too small for text recognition. " +
                     "Please use a full-size scan or photo, at least 1500 px wide.");
    }

    /// <summary>
    /// Android content providers frequently report a display name with no extension (or the raw
    /// URI segment), which would make every picked file look unsupported. The MIME type the picker
    /// reports fills in what the name is missing.
    /// </summary>
    private static string ResolveExtension(FileResult file)
    {
        var extension = Path.GetExtension(file.FileName);
        if (IsSupportedExtension(extension)) return extension;

        if (!string.IsNullOrEmpty(file.ContentType) && MimeExtensions.TryGetValue(file.ContentType, out var fromMime))
            return fromMime;

        return extension;
    }

    private static bool IsSupportedExtension(string extension) =>
        !string.IsNullOrEmpty(extension) &&
        (SpreadsheetExtensions.Contains(extension)
         || extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase)
         || ImageExtensions.Contains(extension));

    private static async Task<string> CopyToCacheAsync(FileResult file, string extension, CancellationToken ct)
    {
        var path = Path.Combine(FileSystem.CacheDirectory, $"syllabus-{Guid.NewGuid():N}{extension}");
        await using var source = await file.OpenReadAsync();
        await using var target = File.Create(path);
        await source.CopyToAsync(target, ct);
        return path;
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) { AppLog.Warn(nameof(SyllabusFileImporter), "Temp file cleanup failed: " + ex.Message); }
    }
}
