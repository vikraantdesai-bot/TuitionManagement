using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.Api.Endpoints;

public sealed record MonthlyFeeRequest(int StudentId, int Month, int Year);
public sealed record GenerateFeesRequest(int Month, int Year);

public static class FeeEndpoints
{
    public static void MapFeeEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapPost("/fees/monthly", async (
            MonthlyFeeRequest request, IFeeService fees, CancellationToken ct) =>
            await fees.GetOrCreateMonthlyFeeAsync(request.StudentId, request.Month, request.Year, ct) is { } row
                ? Results.Ok(row)
                : Results.NotFound());

        api.MapPost("/fees/generate", async (
            GenerateFeesRequest request, IFeeService fees, CancellationToken ct) =>
            Results.Ok(new CountResponse(await fees.GenerateMonthlyFeesForAllAsync(request.Month, request.Year, ct))));

        api.MapGet("/fees/grid", async (
            int month, int year, string? term, string? className, IFeeService fees, CancellationToken ct) =>
            Results.Ok(await fees.GetFeeGridAsync(month, year, term, className, ct)));

        api.MapGet("/fees/students/{studentId:int}/history", async (
            int studentId, IFeeService fees, CancellationToken ct) =>
            Results.Ok(await fees.GetStudentHistoryAsync(studentId, ct)));

        api.MapGet("/fees/pending", async (string? term, IFeeService fees, CancellationToken ct) =>
            Results.Ok(await fees.GetPendingAsync(term, ct)));

        api.MapGet("/payments", async (
            int? studentId, PaymentMode? mode, DateTime? from, DateTime? to,
            IFeeService fees, CancellationToken ct) =>
            Results.Ok(await fees.GetPaymentsAsync(studentId, mode, from, to, ct)));

        api.MapPost("/payments", async (PaymentInput input, IFeeService fees, CancellationToken ct) =>
            Results.Ok(await fees.RecordPaymentAsync(input, ct)));
    }
}
