using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.Api.Endpoints;

public static class ReportEndpoints
{
    public static void MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapGet("/reports/students", async (
            string? className, StudentStatus? status, IReportService reports, CancellationToken ct) =>
            Results.Ok(await reports.GetStudentReportAsync(className, status, ct)));

        api.MapGet("/reports/fees", async (
            int? month, int? year, PaymentStatus? status, IReportService reports, CancellationToken ct) =>
            Results.Ok(await reports.GetFeeReportAsync(month, year, status, ct)));

        api.MapGet("/reports/outstanding", async (IReportService reports, CancellationToken ct) =>
            Results.Ok(await reports.GetOutstandingReportAsync(ct)));

        api.MapGet("/reports/syllabus-progress", async (
            string? className, IReportService reports, CancellationToken ct) =>
            Results.Ok(await reports.GetSyllabusProgressReportAsync(className, ct)));
    }
}
