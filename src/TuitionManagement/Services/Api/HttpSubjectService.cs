using TuitionManagement.Helpers;
using TuitionManagement.Models;

namespace TuitionManagement.Services.Api;

/// <summary>ISubjectService over the HTTP API.</summary>
public sealed class HttpSubjectService : ISubjectService
{
    private readonly ApiClient _api;

    public HttpSubjectService(ApiClient api) => _api = api;

    public Task<IReadOnlyList<Subject>> SearchAsync(string? term, string? className, bool? isActive, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<Subject>>(
            "api/subjects" + ApiClient.Query(("term", term), ("className", className), ("isActive", isActive)), ct);

    public Task<IReadOnlyList<Subject>> GetActiveAsync(CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<Subject>>("api/subjects/active", ct);

    public Task<Subject?> GetAsync(int subjectId, CancellationToken ct = default) =>
        _api.GetOptionalAsync<Subject>($"api/subjects/{subjectId}", ct);

    public async Task<ValidationResult> ValidateAsync(Subject subject, bool isNew, CancellationToken ct = default)
    {
        var response = await _api.PostAsync<ValidationResponse>("api/subjects/validate",
            new { Subject = subject, IsNew = isNew }, ct);

        var result = new ValidationResult();
        foreach (var (field, message) in response.Errors)
            result.AddError(field, message);
        return result;
    }

    public async Task<int> CreateAsync(Subject subject, CancellationToken ct = default) =>
        (await _api.PostAsync<IdResponse>("api/subjects", subject, ct)).Id;

    public Task UpdateAsync(Subject subject, CancellationToken ct = default) =>
        _api.PutAsync($"api/subjects/{subject.SubjectId}", subject, ct);

    public Task SetActiveAsync(int subjectId, bool isActive, CancellationToken ct = default) =>
        _api.PostAsync($"api/subjects/{subjectId}/set-active", new { IsActive = isActive }, ct);

    public Task DeleteAsync(int subjectId, CancellationToken ct = default) =>
        _api.DeleteAsync($"api/subjects/{subjectId}", ct);

    public Task<IReadOnlyList<StudentSubject>> GetStudentSubjectsAsync(int studentId, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<StudentSubject>>($"api/students/{studentId}/subjects", ct);

    public async Task<bool> IsAssignedAsync(int studentId, int subjectId, string? academicYear, CancellationToken ct = default) =>
        (await _api.GetAsync<ValueResponse<bool>>(
            $"api/students/{studentId}/subjects/{subjectId}/assigned" + ApiClient.Query(("academicYear", academicYear)), ct)).Value;

    public Task AssignAsync(int studentId, int subjectId, string? academicYear, decimal? fee = null, CancellationToken ct = default) =>
        _api.PostAsync($"api/students/{studentId}/subjects",
            new { SubjectId = subjectId, AcademicYear = academicYear, Fee = fee }, ct);

    public Task UnassignAsync(int studentSubjectId, CancellationToken ct = default) =>
        _api.DeleteAsync($"api/student-subjects/{studentSubjectId}", ct);
}
