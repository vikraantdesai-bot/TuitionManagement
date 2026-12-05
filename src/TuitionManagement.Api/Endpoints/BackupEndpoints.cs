using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.Api.Endpoints;

public static class BackupEndpoints
{
    public static void MapBackupEndpoints(this IEndpointRouteBuilder app)
    {
        // A backup holds every record in the database, so only administrators may take one.
        var api = app.MapGroup("/api").RequireAuthorization(policy => policy.RequireRole(nameof(UserRole.Admin)));

        // Returns the .sql script to the caller and also keeps a copy on the server
        // (Backup:Folder in appsettings.json, default "Backups" next to the API executable).
        api.MapPost("/backup", async (
            IBackupService backups, IConfiguration config, ILoggerFactory loggers, CancellationToken ct) =>
        {
            var logger = loggers.CreateLogger("Backup");
            var backup = await backups.CreateBackupAsync(ct);

            try
            {
                var folder = config["Backup:Folder"];
                if (string.IsNullOrWhiteSpace(folder)) folder = "Backups";
                if (!Path.IsPathRooted(folder)) folder = Path.Combine(AppContext.BaseDirectory, folder);
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, backup.FileName);
                await File.WriteAllBytesAsync(path, backup.Content, ct);
                logger.LogInformation("Database backup saved to {Path}: {Summary}", path, backup.Summary);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The caller still receives the backup; the server copy is a convenience.
                logger.LogWarning(ex, "Database backup created but could not be saved on the server.");
            }

            return Results.Ok(backup);
        });
    }
}
