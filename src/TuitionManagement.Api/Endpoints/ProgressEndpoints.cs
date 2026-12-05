using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.Api.Endpoints;

public sealed record SetTopicStatusRequest(TopicStatus Status, string? Remarks);

public sealed record SetChapterStatusRequest(TopicStatus Status, string? Remarks);

public static class ProgressEndpoints
{
    public static void MapProgressEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapGet("/progress/students/{studentId:int}/subjects", async (
            int studentId, IProgressService progress, CancellationToken ct) =>
            Results.Ok(await progress.GetSubjectProgressAsync(studentId, ct)));

        api.MapGet("/progress/students/{studentId:int}/syllabi/{syllabusId:int}/topics", async (
            int studentId, int syllabusId, IProgressService progress, CancellationToken ct) =>
            Results.Ok(await progress.GetTopicTreeAsync(studentId, syllabusId, ct)));

        api.MapPost("/progress/students/{studentId:int}/topics/{topicId:int}/status", async (
            int studentId, int topicId, SetTopicStatusRequest request, IProgressService progress, CancellationToken ct) =>
        {
            await progress.SetTopicStatusAsync(studentId, topicId, request.Status, request.Remarks, ct);
            return Results.NoContent();
        });

        api.MapPost("/progress/students/{studentId:int}/chapters/{chapterId:int}/status", async (
            int studentId, int chapterId, SetChapterStatusRequest request, IProgressService progress, CancellationToken ct) =>
        {
            await progress.SetChapterStatusAsync(studentId, chapterId, request.Status, request.Remarks, ct);
            return Results.NoContent();
        });

        api.MapGet("/progress/students/{studentId:int}/syllabus-ids", async (
            int studentId, IProgressService progress, CancellationToken ct) =>
            Results.Ok(new ValueResponse<List<int>>((await progress.GetSyllabusIdsForStudentAsync(studentId, ct)).ToList())));
    }
}
