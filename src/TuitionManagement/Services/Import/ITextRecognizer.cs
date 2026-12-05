using TuitionManagement.Models;

namespace TuitionManagement.Services.Import;

/// <summary>Offline OCR for a single image. Windows uses the built-in OCR engine; mobile
/// builds send the image to the API server, which runs the same Windows OCR engine.</summary>
public interface ITextRecognizer
{
    Task<OcrRecognition> RecognizeAsync(byte[] image, string sourceName, CancellationToken ct = default);
}

/// <summary>Renders one page of a PDF to an image so it can be OCR'd.</summary>
public interface IPdfPageRenderer
{
    Task<byte[]> RenderPageAsync(string pdfPath, int pageIndex, CancellationToken ct = default);
}

/// <summary>Used on platforms without a PDF rasterizer (scanned pages report a warning).</summary>
public sealed class UnsupportedPdfPageRenderer : IPdfPageRenderer
{
    public Task<byte[]> RenderPageAsync(string pdfPath, int pageIndex, CancellationToken ct = default) =>
        throw new NotSupportedException("Scanned PDF pages cannot be read on this platform. Import the pages as images instead.");
}
