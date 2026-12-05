using TuitionManagement.Helpers;
using TuitionManagement.Models;

namespace TuitionManagement.Services.Api;

/// <summary>ISyllabusService over the HTTP API.</summary>
public sealed class HttpSyllabusService : ISyllabusService
{
    private readonly ApiClient _api;

    public HttpSyllabusService(ApiClient api) => _api = api;

    public Task<IReadOnlyList<Syllabus>> GetSyllabiAsync(string? className, int? subjectId, string? academicYear, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<Syllabus>>(
            "api/syllabi" + ApiClient.Query(("className", className), ("subjectId", subjectId), ("academicYear", academicYear)), ct);

    public Task<Syllabus?> GetSyllabusTreeAsync(int syllabusId, CancellationToken ct = default) =>
        _api.GetOptionalAsync<Syllabus>($"api/syllabi/{syllabusId}/tree", ct);

    public async Task<int> CreateSyllabusAsync(Syllabus syllabus, CancellationToken ct = default) =>
        (await _api.PostAsync<IdResponse>("api/syllabi", syllabus, ct)).Id;

    public async Task<ValidationResult> ValidateSyllabusAsync(Syllabus syllabus, bool isNew, CancellationToken ct = default)
    {
        var response = await _api.PostAsync<ValidationResponse>("api/syllabi/validate",
            new { Syllabus = syllabus, IsNew = isNew }, ct);

        var result = new ValidationResult();
        foreach (var (field, message) in response.Errors)
            result.AddError(field, message);
        return result;
    }

    public async Task<int> AddChapterAsync(int syllabusId, string name, int? order, CancellationToken ct = default) =>
        (await _api.PostAsync<IdResponse>($"api/syllabi/{syllabusId}/chapters", new { Name = name, Order = order }, ct)).Id;

    public Task UpdateChapterAsync(int chapterId, string name, int chapterNumber, CancellationToken ct = default) =>
        _api.PutAsync($"api/chapters/{chapterId}/details", new { Name = name, ChapterNumber = chapterNumber }, ct);

    public Task DeleteChapterAsync(int chapterId, CancellationToken ct = default) =>
        _api.DeleteAsync($"api/chapters/{chapterId}", ct);

    public async Task<int> AddTopicAsync(int chapterId, string name, string? description, int? order, CancellationToken ct = default) =>
        (await _api.PostAsync<IdResponse>($"api/chapters/{chapterId}/topics",
            new { Name = name, Description = description, Order = order }, ct)).Id;

    public Task UpdateTopicAsync(SyllabusTopic topic, CancellationToken ct = default) =>
        _api.PutAsync($"api/topics/{topic.TopicId}", topic, ct);

    public Task DeleteTopicAsync(int topicId, CancellationToken ct = default) =>
        _api.DeleteAsync($"api/topics/{topicId}", ct);
}
