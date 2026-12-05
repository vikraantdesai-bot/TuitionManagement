using TuitionManagement.Models;

namespace TuitionManagement.Services.Api;

/// <summary>IProgressService over the HTTP API.</summary>
public sealed class HttpProgressService : IProgressService
{
    private readonly ApiClient _api;

    public HttpProgressService(ApiClient api) => _api = api;

    public Task<IReadOnlyList<SubjectProgressSummary>> GetSubjectProgressAsync(int studentId, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<SubjectProgressSummary>>($"api/progress/students/{studentId}/subjects", ct);

    public Task<IReadOnlyList<ChapterProgressItem>> GetTopicTreeAsync(int studentId, int syllabusId, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<ChapterProgressItem>>($"api/progress/students/{studentId}/syllabi/{syllabusId}/topics", ct);

    public Task SetTopicStatusAsync(int studentId, int topicId, TopicStatus status, string? remarks, CancellationToken ct = default) =>
        _api.PostAsync($"api/progress/students/{studentId}/topics/{topicId}/status", new { Status = status, Remarks = remarks }, ct);

    public Task SetChapterStatusAsync(int studentId, int chapterId, TopicStatus status, string? remarks, CancellationToken ct = default) =>
        _api.PostAsync($"api/progress/students/{studentId}/chapters/{chapterId}/status", new { Status = status, Remarks = remarks }, ct);

    public async Task<IReadOnlyList<int>> GetSyllabusIdsForStudentAsync(int studentId, CancellationToken ct = default) =>
        (await _api.GetAsync<ValueResponse<List<int>>>($"api/progress/students/{studentId}/syllabus-ids", ct)).Value;
}
