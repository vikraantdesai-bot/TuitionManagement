using TuitionManagement.Models;

namespace TuitionManagement.Services.Api;

/// <summary>IAttendanceService over the HTTP API.</summary>
public sealed class HttpAttendanceService : IAttendanceService
{
    private readonly ApiClient _api;

    public HttpAttendanceService(ApiClient api) => _api = api;

    public Task<IReadOnlyList<AttendanceRow>> GetDayAsync(DateTime date, string? className, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<AttendanceRow>>(
            "api/attendance/day" + ApiClient.Query(("date", date.Date), ("className", className)), ct);

    public async Task<int> SaveDayAsync(DateTime date, IEnumerable<AttendanceEntry> entries, CancellationToken ct = default) =>
        (await _api.PostAsync<CountResponse>("api/attendance/day",
            new { Date = date.Date, Entries = entries.ToList() }, ct)).Count;

    public Task<IReadOnlyList<AttendanceMonthRow>> GetMonthAsync(
        int year, int month, string? className, int? studentId, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<AttendanceMonthRow>>(
            "api/attendance/month" + ApiClient.Query(
                ("year", year), ("month", month), ("className", className), ("studentId", studentId)), ct);

    public Task<IReadOnlyList<AttendanceRow>> GetRecentAsync(int studentId, int take, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<AttendanceRow>>(
            $"api/attendance/students/{studentId}/recent" + ApiClient.Query(("take", take)), ct);
}
