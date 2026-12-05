using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.Api.Endpoints;

public sealed record ValidateSyllabusRequest(Syllabus Syllabus, bool IsNew);
public sealed record AddChapterRequest(string Name, int? Order);
public sealed record ChapterDetailsRequest(string? Name, int? ChapterNumber);
public sealed record AddTopicRequest(string Name, string? Description, int? Order);

public static class SyllabusEndpoints
{
    public static void MapSyllabusEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapGet("/syllabi", async (
            string? className, int? subjectId, string? academicYear, ISyllabusService syllabi, CancellationToken ct) =>
            Results.Ok(await syllabi.GetSyllabiAsync(className, subjectId, academicYear, ct)));

        api.MapGet("/syllabi/{syllabusId:int}/tree", async (
            int syllabusId, ISyllabusService syllabi, CancellationToken ct) =>
            await syllabi.GetSyllabusTreeAsync(syllabusId, ct) is { } syllabus
                ? Results.Ok(syllabus)
                : Results.NotFound());

        api.MapPost("/syllabi/validate", async (
            ValidateSyllabusRequest request, ISyllabusService syllabi, CancellationToken ct) =>
        {
            var result = await syllabi.ValidateSyllabusAsync(request.Syllabus, request.IsNew, ct);
            return Results.Ok(new ValidationResponse(result.Errors));
        });

        api.MapPost("/syllabi", async (Syllabus syllabus, ISyllabusService syllabi, CancellationToken ct) =>
            Results.Ok(new IdResponse(await syllabi.CreateSyllabusAsync(syllabus, ct))));

        api.MapPost("/syllabi/{syllabusId:int}/chapters", async (
            int syllabusId, AddChapterRequest request, ISyllabusService syllabi, CancellationToken ct) =>
            Results.Ok(new IdResponse(await syllabi.AddChapterAsync(syllabusId, request.Name, request.Order, ct))));

        api.MapPut("/chapters/{chapterId:int}/details", async (
            int chapterId, ChapterDetailsRequest request, ISyllabusService syllabi, CancellationToken ct) =>
        {
            var name = request.Name?.Trim();
            if (string.IsNullOrEmpty(name))
                return Results.BadRequest(new { detail = "Chapter name is required." });
            if (name.Length > 200)
                return Results.BadRequest(new { detail = "Chapter names are limited to 200 characters." });
            if (request.ChapterNumber is not { } number || number < 1 || number > 9999)
                return Results.BadRequest(new { detail = "Chapter number must be between 1 and 9999." });

            await syllabi.UpdateChapterAsync(chapterId, name, number, ct);
            return Results.NoContent();
        });

        api.MapDelete("/chapters/{chapterId:int}", async (
            int chapterId, ISyllabusService syllabi, CancellationToken ct) =>
        {
            await syllabi.DeleteChapterAsync(chapterId, ct);
            return Results.NoContent();
        });

        api.MapPost("/chapters/{chapterId:int}/topics", async (
            int chapterId, AddTopicRequest request, ISyllabusService syllabi, CancellationToken ct) =>
            Results.Ok(new IdResponse(
                await syllabi.AddTopicAsync(chapterId, request.Name, request.Description, request.Order, ct))));

        api.MapPut("/topics/{topicId:int}", async (
            int topicId, SyllabusTopic topic, ISyllabusService syllabi, CancellationToken ct) =>
        {
            topic.TopicId = topicId;
            await syllabi.UpdateTopicAsync(topic, ct);
            return Results.NoContent();
        });

        api.MapDelete("/topics/{topicId:int}", async (
            int topicId, ISyllabusService syllabi, CancellationToken ct) =>
        {
            await syllabi.DeleteTopicAsync(topicId, ct);
            return Results.NoContent();
        });
    }
}
