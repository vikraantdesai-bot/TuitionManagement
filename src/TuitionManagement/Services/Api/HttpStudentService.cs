using TuitionManagement.Helpers;
using TuitionManagement.Models;

namespace TuitionManagement.Services.Api;

/// <summary>IStudentService over the HTTP API.</summary>
public sealed class HttpStudentService : IStudentService
{
    private readonly ApiClient _api;

    public HttpStudentService(ApiClient api) => _api = api;

    public Task<IReadOnlyList<Student>> SearchAsync(string? term, StudentStatus? status, string? className, bool includeInactive, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<Student>>(
            "api/students" + ApiClient.Query(
                ("term", term),
                ("status", status),
                ("className", className),
                ("includeInactive", includeInactive)), ct);

    public Task<Student?> GetAsync(int studentId, CancellationToken ct = default) =>
        _api.GetOptionalAsync<Student>($"api/students/{studentId}", ct);

    public Task<Student?> GetWithDetailsAsync(int studentId, CancellationToken ct = default) =>
        _api.GetOptionalAsync<Student>($"api/students/{studentId}/details", ct);

    public async Task<ValidationResult> ValidateAsync(Student student, bool isNew, CancellationToken ct = default)
    {
        var response = await _api.PostAsync<ValidationResponse>("api/students/validate",
            new { Student = student, IsNew = isNew }, ct);

        var result = new ValidationResult();
        foreach (var (field, message) in response.Errors)
            result.AddError(field, message);
        return result;
    }

    public async Task<int> CreateAsync(Student student, CancellationToken ct = default) =>
        (await _api.PostAsync<IdResponse>("api/students", student, ct)).Id;

    public Task UpdateAsync(Student student, CancellationToken ct = default) =>
        _api.PutAsync($"api/students/{student.StudentId}", student, ct);

    public Task DeactivateAsync(int studentId, CancellationToken ct = default) =>
        _api.PostAsync($"api/students/{studentId}/deactivate", null, ct);

    public async Task<string> GetNextAdmissionNumberAsync(CancellationToken ct = default) =>
        (await _api.GetAsync<ValueResponse<string>>("api/students/next-admission-number", ct)).Value;

    public async Task<IReadOnlyList<string>> GetClassNamesAsync(CancellationToken ct = default) =>
        (await _api.GetAsync<ValueResponse<List<string>>>("api/students/class-names", ct)).Value;
}
