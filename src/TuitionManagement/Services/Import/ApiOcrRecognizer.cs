using TuitionManagement.Models;
using TuitionManagement.Services.Api;

namespace TuitionManagement.Services.Import;

/// <summary>Mobile OCR path: the image is uploaded to the API, which runs Windows OCR.</summary>
public sealed class ApiOcrRecognizer : ITextRecognizer
{
    private readonly ApiClient _api;

    public ApiOcrRecognizer(ApiClient api) => _api = api;

    public async Task<OcrRecognition> RecognizeAsync(byte[] image, string sourceName, CancellationToken ct = default)
    {
        var response = await _api.PostBytesAsync<OcrResponse>(
            "api/ocr", image, "application/octet-stream", ct).ConfigureAwait(false);

        if (!response.Success)
            throw new InvalidOperationException(response.Error ?? "The server could not read the image.");

        return new OcrRecognition(response.Text ?? string.Empty,
            response.Diagnostics ?? new OcrDiagnostics(0, 0, 0, 0));
    }
}
