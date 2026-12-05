namespace TuitionManagement.Services.Pdf;

/// <summary>
/// Writes generated PDFs straight into the device's Downloads folder. Used on Windows and Android
/// because the toolkit's save picker can come back "cancelled" without ever showing a dialog there.
/// </summary>
public static class PdfFileStore
{
    /// <summary>Returns a user-facing location ("Downloads/Registration-....pdf" on Android).</summary>
    public static async Task<string> SaveToDownloadsAsync(string fileName, byte[] pdf, string mimeType = "application/pdf")
    {
#if ANDROID
        return await Task.Run(() => SaveOnAndroid(fileName, pdf, mimeType));
#else
        var folder = DownloadsFolder();
        Directory.CreateDirectory(folder);
        var path = UniquePath(folder, fileName);
        await File.WriteAllBytesAsync(path, pdf);
        return path;
#endif
    }

    public static string DownloadsFolder()
    {
#if WINDOWS
        try
        {
            var downloads = Windows.Storage.UserDataPaths.GetDefault().Downloads;
            if (!string.IsNullOrWhiteSpace(downloads) && Directory.Exists(downloads)) return downloads;
        }
        catch
        {
            // Fall back to the conventional profile location below.
        }
#endif
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(profile)) return Path.Combine(profile, "Downloads");
        return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    }

    public static string UniquePath(string folder, string fileName)
    {
        var path = Path.Combine(folder, fileName);
        if (!File.Exists(path)) return path;

        var name = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        for (var i = 2; ; i++)
        {
            path = Path.Combine(folder, $"{name} ({i}){extension}");
            if (!File.Exists(path)) return path;
        }
    }

#if ANDROID
    // Scoped storage (Android 10+) only allows writing to Downloads through MediaStore; it needs no permission.
    private static string SaveOnAndroid(string fileName, byte[] pdf, string mimeType)
    {
        var context = Android.App.Application.Context;
        var downloads = Path.Combine(Android.OS.Environment.DirectoryDownloads ?? "Download", fileName);

        if (!OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            // Older devices have no MediaStore Downloads collection: use the app's own external folder.
            var folder = context.GetExternalFilesDir(Android.OS.Environment.DirectoryDownloads)?.AbsolutePath
                         ?? context.FilesDir?.AbsolutePath
                         ?? throw new IOException("No writable folder is available on this device.");
            Directory.CreateDirectory(folder);
            var path = UniquePath(folder, fileName);
            File.WriteAllBytes(path, pdf);
            return path;
        }

        var resolver = context.ContentResolver ?? throw new IOException("Android content resolver is unavailable.");
        var values = new Android.Content.ContentValues();
        values.Put(Android.Provider.MediaStore.IMediaColumns.DisplayName, fileName);
        values.Put(Android.Provider.MediaStore.IMediaColumns.MimeType, mimeType);
        values.Put(Android.Provider.MediaStore.IMediaColumns.RelativePath,
            (Android.OS.Environment.DirectoryDownloads ?? "Download") + "/");
        values.Put(Android.Provider.MediaStore.IMediaColumns.IsPending, 1);

        var uri = resolver.Insert(Android.Provider.MediaStore.Downloads.ExternalContentUri, values)
                  ?? throw new IOException("Android did not create the Downloads entry.");
        using (var stream = resolver.OpenOutputStream(uri)
                             ?? throw new IOException("Android did not open the Downloads file."))
        {
            stream.Write(pdf, 0, pdf.Length);
        }

        // Pending files stay hidden from other apps until they are published.
        values.Clear();
        values.Put(Android.Provider.MediaStore.IMediaColumns.IsPending, 0);
        resolver.Update(uri, values, null, null);

        return downloads;
    }
#endif
}
