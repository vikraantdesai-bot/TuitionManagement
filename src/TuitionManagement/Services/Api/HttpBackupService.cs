namespace TuitionManagement.Services.Api;

/// <summary>IBackupService over the HTTP API: the server builds the script and returns it.</summary>
public sealed class HttpBackupService : IBackupService
{
    private readonly ApiClient _api;

    public HttpBackupService(ApiClient api) => _api = api;

    public Task<DatabaseBackup> CreateBackupAsync(CancellationToken ct = default) =>
        _api.PostAsync<DatabaseBackup>("api/backup", null, ct);
}
