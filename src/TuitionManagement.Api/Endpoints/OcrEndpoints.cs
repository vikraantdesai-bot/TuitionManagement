using TuitionManagement.Api.Services;
using TuitionManagement.Models;

namespace TuitionManagement.Api.Endpoints;

public static class OcrEndpoints
{
    private const int MaxImageBytes = 20 * 1024 * 1024;

    public static void MapOcrEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        // Raw image bytes in, recognized text out. Used by the mobile syllabus importer.
        api.MapPost("/ocr", async (HttpRequest request, CancellationToken ct) =>
        {
            if (request.ContentLength is > MaxImageBytes)
                return Results.BadRequest(new OcrResponse(false, null, "The image is larger than 20 MB."));

            using var buffer = new MemoryStream();
            await request.Body.CopyToAsync(buffer, ct);
            if (buffer.Length == 0)
                return Results.BadRequest(new OcrResponse(false, null, "No image data was received."));
            if (buffer.Length > MaxImageBytes)
                return Results.BadRequest(new OcrResponse(false, null, "The image is larger than 20 MB."));

            try
            {
                var recognition = await WindowsImageOcr.RecognizeAsync(buffer.ToArray(), ct);
                return Results.Ok(new OcrResponse(true, recognition.Text, null, recognition.Diagnostics));
            }
            catch (Exception ex)
            {
                return Results.Json(
                    new OcrResponse(false, null, "OCR failed: " + ex.Message),
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        });
    }
}
