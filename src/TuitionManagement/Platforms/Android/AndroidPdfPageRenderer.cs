using Android.Graphics;
using Android.Graphics.Pdf;
using Android.OS;
using TuitionManagement.Services.Import;
using Bitmap = Android.Graphics.Bitmap;
using Color = Android.Graphics.Color;

namespace TuitionManagement.Platforms.Android;

/// <summary>Rasterizes a PDF page with Android's PdfRenderer; the image is then OCR'd by the API.</summary>
public sealed class AndroidPdfPageRenderer : IPdfPageRenderer
{
    public Task<byte[]> RenderPageAsync(string pdfPath, int pageIndex, CancellationToken ct = default) =>
        Task.Run(() =>
        {
            using var file = new Java.IO.File(pdfPath);
            using var descriptor = ParcelFileDescriptor.Open(file, ParcelFileMode.ReadOnly);
            using var renderer = new PdfRenderer(descriptor);
            using var page = renderer.OpenPage(pageIndex);

            const int width = 1600;
            var height = Math.Max(1, (int)(width * (double)page.Height / Math.Max(1, page.Width)));
            using var bitmap = Bitmap.CreateBitmap(width, height, Bitmap.Config.Argb8888!)!;
            bitmap.EraseColor(Color.White);
            page.Render(bitmap, null, null, PdfRenderMode.ForDisplay);

            using var buffer = new MemoryStream();
            bitmap.Compress(Bitmap.CompressFormat.Jpeg!, 85, buffer);
            return buffer.ToArray();
        }, ct);
}
