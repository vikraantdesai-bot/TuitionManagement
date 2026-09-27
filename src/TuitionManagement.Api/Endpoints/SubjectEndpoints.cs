using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.Api.Endpoints;

public sealed record ValidateSubjectRequest(Subject Subject, bool IsNew);
public sealed record SetSubjectActiveRequest(bool IsActive);
public sealed record AssignSubjectRequest(int SubjectId, string? AcademicYear, decimal? Fee);

public static class SubjectEndpoints
{
    public static void MapSubjectEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapGet("/subjects", async (
            string? term, string? className, bool? isActive, ISubjectService subjects, CancellationToken ct) =>
            Results.Ok(await subjects.SearchAsync(term, className, isActive, ct)));

        api.MapGet("/subjects/active", async (ISubjectService subjects, CancellationToken ct) =>
            Results.Ok(await subjects.GetActiveAsync(ct)));

        api.MapGet("/subjects/{subjectId:int}", async (int subjectId, ISubjectService subjects, CancellationToken ct) =>
            await subjects.GetAsync(subjectId, ct) is { } subject ? Results.Ok(subject) : Results.NotFound());

        api.MapPost("/subjects/validate", async (
            ValidateSubjectRequest request, ISubjectService subjects, CancellationToken ct) =>
        {
            var result = await subjects.ValidateAsync(request.Subject, request.IsNew, ct);
            return Results.Ok(new ValidationResponse(result.Errors));
        });

        api.MapPost("/subjects", async (Subject subject, ISubjectService subjects, CancellationToken ct) =>
            Results.Ok(new IdResponse(await subjects.CreateAsync(subject, ct))));

        api.MapPut("/subjects/{subjectId:int}", async (
            int subjectId, Subject subject, ISubjectService subjects, CancellationToken ct) =>
        {
            subject.SubjectId = subjectId;
            await subjects.UpdateAsync(subject, ct);
            return Results.NoContent();
        });

        api.MapPost("/subjects/{subjectId:int}/set-active", async (
            int subjectId, SetSubjectActiveRequest request, ISubjectService subjects, CancellationToken ct) =>
        {
            await subjects.SetActiveAsync(subjectId, request.IsActive, ct);
            return Results.NoContent();
        });

        api.MapDelete("/subjects/{subjectId:int}", async (
            int subjectId, ISubjectService subjects, CancellationToken ct) =>
        {
            await subjects.DeleteAsync(subjectId, ct);
            return Results.NoContent();
        });

        api.MapGet("/students/{studentId:int}/subjects", async (
            int studentId, ISubjectService subjects, CancellationToken ct) =>
            Results.Ok(await subjects.GetStudentSubjectsAsync(studentId, ct)));

        api.MapGet("/students/{studentId:int}/subjects/{subjectId:int}/assigned", async (
            int studentId, int subjectId, string? academicYear, ISubjectService subjects, CancellationToken ct) =>
            Results.Ok(new ValueResponse<bool>(
                await subjects.IsAssignedAsync(studentId, subjectId, academicYear, ct))));

        api.MapPost("/students/{studentId:int}/subjects", async (
            int studentId, AssignSubjectRequest request, ISubjectService subjects, CancellationToken ct) =>
        {
            await subjects.AssignAsync(studentId, request.SubjectId, request.AcademicYear, request.Fee, ct);
            return Results.NoContent();
        });

        api.MapDelete("/student-subjects/{studentSubjectId:int}", async (
            int studentSubjectId, ISubjectService subjects, CancellationToken ct) =>
        {
            await subjects.UnassignAsync(studentSubjectId, ct);
            return Results.NoContent();
        });
    }
}
