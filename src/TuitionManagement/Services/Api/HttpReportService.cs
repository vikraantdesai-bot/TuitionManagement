using TuitionManagement.Models;

namespace TuitionManagement.Services.Api;

/// <summary>IReportService over the HTTP API.</summary>
public sealed class HttpReportService : IReportService
{
    private readonly ApiClient _api;

    public HttpReportService(ApiClient api) => _api = api;

    public Task<IReadOnlyList<StudentReportRow>> GetStudentReportAsync(string? className, StudentStatus? status, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<StudentReportRow>>(
            "api/reports/students" + ApiClient.Query(("className", className), ("status", status)), ct);

    public Task<IReadOnlyList<FeeRow>> GetFeeReportAsync(int? month, int? year, PaymentStatus? status, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<FeeRow>>(
            "api/reports/fees" + ApiClient.Query(("month", month), ("year", year), ("status", status)), ct);

    public Task<IReadOnlyList<OutstandingReportRow>> GetOutstandingReportAsync(CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<OutstandingReportRow>>("api/reports/outstanding", ct);

    public Task<IReadOnlyList<SyllabusProgressReportRow>> GetSyllabusProgressReportAsync(string? className, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<SyllabusProgressReportRow>>(
            "api/reports/syllabus-progress" + ApiClient.Query(("className", className)), ct);
}
