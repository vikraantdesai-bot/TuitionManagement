using Microsoft.Maui.Devices;

namespace TuitionManagement.Services.Import;

public static class SyllabusImportFileTypes
{
    /// <summary>Excel workbooks, CSV, PDF and images. Android filters by MIME type.</summary>
    public static FilePickerFileType All { get; } = new(new Dictionary<DevicePlatform, IEnumerable<string>>
    {
        [DevicePlatform.WinUI] = new[] { ".xlsx", ".xls", ".csv", ".pdf", ".png", ".jpg", ".jpeg", ".bmp", ".webp", ".tif", ".tiff" },
        [DevicePlatform.Android] = new[]
        {
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "application/vnd.ms-excel",
            "text/csv",
            "text/comma-separated-values",
            "application/pdf",
            "image/*",
        },
        [DevicePlatform.iOS] = new[] { "org.openxmlformats.spreadsheetml.sheet", "com.microsoft.excel.xls", "public.comma-separated-values-text", "com.adobe.pdf", "public.image" },
        [DevicePlatform.MacCatalyst] = new[] { "org.openxmlformats.spreadsheetml.sheet", "com.microsoft.excel.xls", "public.comma-separated-values-text", "com.adobe.pdf", "public.image" },
    });
}
