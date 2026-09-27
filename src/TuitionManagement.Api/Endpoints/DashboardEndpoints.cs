using TuitionManagement.Services;

namespace TuitionManagement.Api.Endpoints;

public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapGet("/dashboard", async (
            int? newAdmissionWithinDays, IDashboardService dashboard, CancellationToken ct) =>
            Results.Ok(await dashboard.GetStatsAsync(newAdmissionWithinDays ?? 30, ct)));
    }
}
