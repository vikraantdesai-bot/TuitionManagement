using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace TuitionManagement.Services.Import;

public static class SyllabusPdfReader
{
    /// <summary>
    /// Text of each page, in page order. Uses the content-order extractor because Page.Text
    /// concatenates everything onto one line, and the outline parser works line by line.
    /// </summary>
    public static List<string> ReadPages(string path)
    {
        using var document = PdfDocument.Open(path);
        return document.GetPages()
            .Select(page => ContentOrderTextExtractor.GetText(page) ?? string.Empty)
            .ToList();
    }

    /// <summary>A page with fewer letters than this is treated as scanned and OCR'd instead.</summary>
    public static bool HasUsableText(string? pageText) =>
        pageText is not null && pageText.Count(char.IsLetter) >= 20;
}
