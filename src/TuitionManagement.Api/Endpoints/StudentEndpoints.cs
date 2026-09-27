using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.Api.Endpoints;

public sealed record ValidateStudentRequest(Student Student, bool IsNew);

public static class StudentEndpoints
{
    public static void MapStudentEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapGet("/students", async (
            string? term, StudentStatus? status, string? className, bool? includeInactive,
            IStudentService students, CancellationToken ct) =>
            Results.Ok(await students.SearchAsync(term, status, className, includeInactive ?? false, ct)));

        api.MapGet("/students/next-admission-number", async (IStudentService students, CancellationToken ct) =>
            Results.Ok(new ValueResponse<string>(await students.GetNextAdmissionNumberAsync(ct))));

        api.MapGet("/students/class-names", async (IStudentService students, CancellationToken ct) =>
            Results.Ok(new ValueResponse<List<string>>((await students.GetClassNamesAsync(ct)).ToList())));

        api.MapGet("/students/{studentId:int}", async (int studentId, IStudentService students, CancellationToken ct) =>
            await students.GetAsync(studentId, ct) is { } student ? Results.Ok(student) : Results.NotFound());

        api.MapGet("/students/{studentId:int}/details", async (int studentId, IStudentService students, CancellationToken ct) =>
            await students.GetWithDetailsAsync(studentId, ct) is { } student ? Results.Ok(student) : Results.NotFound());

        api.MapPost("/students/validate", async (
            ValidateStudentRequest request, IStudentService students, CancellationToken ct) =>
        {
            var result = await students.ValidateAsync(request.Student, request.IsNew, ct);
            return Results.Ok(new ValidationResponse(result.Errors));
        });

        api.MapPost("/students", async (Student student, IStudentService students, CancellationToken ct) =>
            Results.Ok(new IdResponse(await students.CreateAsync(student, ct))));

        api.MapPut("/students/{studentId:int}", async (
            int studentId, Student student, IStudentService students, CancellationToken ct) =>
        {
            student.StudentId = studentId;
            await students.UpdateAsync(student, ct);
            return Results.NoContent();
        });

        api.MapPost("/students/{studentId:int}/deactivate", async (
            int studentId, IStudentService students, CancellationToken ct) =>
        {
            await students.DeactivateAsync(studentId, ct);
            return Results.NoContent();
        });
    }
}
