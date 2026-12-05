using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.Api.Endpoints;

public sealed record SaveAttendanceRequest(DateTime Date, List<AttendanceEntry> Entries);

public static class AttendanceEndpoints
{
    public static void MapAttendanceEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapGet("/attendance/day", async (
            DateTime date, string? className, IAttendanceService attendance, CancellationToken ct) =>
            Results.Ok(await attendance.GetDayAsync(date, className, ct)));

        api.MapPost("/attendance/day", async (
            SaveAttendanceRequest request, IAttendanceService attendance, CancellationToken ct) =>
        {
            var saved = await attendance.SaveDayAsync(request.Date, request.Entries, ct);
            return Results.Ok(new CountResponse(saved));
        });

        api.MapGet("/attendance/month", async (
            int year, int month, string? className, int? studentId,
            IAttendanceService attendance, CancellationToken ct) =>
            Results.Ok(await attendance.GetMonthAsync(year, month, className, studentId, ct)));

        api.MapGet("/attendance/students/{studentId:int}/recent", async (
            int studentId, int? take, IAttendanceService attendance, CancellationToken ct) =>
            Results.Ok(await attendance.GetRecentAsync(studentId, take ?? 15, ct)));
    }
}
