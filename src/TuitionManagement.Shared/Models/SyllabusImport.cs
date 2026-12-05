namespace TuitionManagement.Models;

/// <summary>
/// One chapter (with its topics) discovered by a syllabus file import. Shared so the API's
/// OCR response type and the client's preview use the same contract style.
/// </summary>
public class SyllabusImportChapter
{
    public string Name { get; set; } = string.Empty;
    public List<string> Topics { get; set; } = new();
}

/// <summary>How readable an image was for the OCR engine; drives the low-resolution warning.</summary>
public sealed record OcrDiagnostics(int ImageWidth, int ImageHeight, int LineCount, double AverageWordHeight)
{
    /// <summary>Glyphs this small are below what any offline OCR can read reliably.</summary>
    public bool IsLowResolution => AverageWordHeight > 0 && AverageWordHeight < 11;
}

/// <summary>Recognized text plus the measurements used to judge its quality.</summary>
public sealed record OcrRecognition(string Text, OcrDiagnostics Diagnostics);

/// <summary>Raw OCR result returned by <c>POST /api/ocr</c>.</summary>
public record OcrResponse(bool Success, string? Text, string? Error, OcrDiagnostics? Diagnostics = null);
