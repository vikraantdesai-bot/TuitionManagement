using TuitionManagement.Models;

namespace TuitionManagement.Services.Api;

/// <summary>IDashboardService over the HTTP API.</summary>
public sealed class HttpDashboardService : IDashboardService
{
    private readonly ApiClient _api;

    public HttpDashboardService(ApiClient api) => _api = api;

    public Task<DashboardStats> GetStatsAsync(int newAdmissionWithinDays = 30, CancellationToken ct = default) =>
        _api.GetAsync<DashboardStats>(
            "api/dashboard" + ApiClient.Query(("newAdmissionWithinDays", newAdmissionWithinDays)), ct);
}
