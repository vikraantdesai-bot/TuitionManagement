using System.Runtime.InteropServices.WindowsRuntime;
using TuitionManagement.Services.Import;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace TuitionManagement.Platforms.Windows;

/// <summary>Rasterizes a PDF page with Windows.Data.Pdf so scanned pages can be OCR'd.</summary>
public sealed class WindowsPdfPageRenderer : IPdfPageRenderer
{
    public async Task<byte[]> RenderPageAsync(string pdfPath, int pageIndex, CancellationToken ct = default)
    {
        var file = await StorageFile.GetFileFromPathAsync(pdfPath).AsTask(ct);
        var document = await PdfDocument.LoadFromFileAsync(file).AsTask(ct);
        using var page = document.GetPage((uint)pageIndex);
        using var stream = new InMemoryRandomAccessStream();

        var options = new PdfPageRenderOptions
        {
            DestinationWidth = 1600,
            BackgroundColor = global::Windows.UI.Color.FromArgb(255, 255, 255, 255),
        };
        await page.RenderToStreamAsync(stream, options).AsTask(ct);
        stream.Seek(0);

        var buffer = new byte[stream.Size];
        using var reader = new DataReader(stream.GetInputStreamAt(0));
        await reader.LoadAsync((uint)stream.Size).AsTask(ct);
        reader.ReadBytes(buffer);
        return buffer;
    }
}
