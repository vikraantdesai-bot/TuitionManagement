using TuitionManagement.Models;

namespace TuitionManagement.Services.Api;

/// <summary>IFeeService over the HTTP API.</summary>
public sealed class HttpFeeService : IFeeService
{
    private readonly ApiClient _api;

    public HttpFeeService(ApiClient api) => _api = api;

    public Task<FeeRow?> GetOrCreateMonthlyFeeAsync(int studentId, int month, int year, CancellationToken ct = default) =>
        _api.PostOptionalAsync<FeeRow>("api/fees/monthly", new { StudentId = studentId, Month = month, Year = year }, ct);

    public async Task<int> GenerateMonthlyFeesForAllAsync(int month, int year, CancellationToken ct = default) =>
        (await _api.PostAsync<CountResponse>("api/fees/generate", new { Month = month, Year = year }, ct)).Count;

    public Task<IReadOnlyList<FeeRow>> GetFeeGridAsync(int month, int year, string? term, string? className, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<FeeRow>>(
            "api/fees/grid" + ApiClient.Query(("month", month), ("year", year), ("term", term), ("className", className)), ct);

    public Task<IReadOnlyList<FeeRow>> GetStudentHistoryAsync(int studentId, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<FeeRow>>($"api/fees/students/{studentId}/history", ct);

    public Task<IReadOnlyList<PendingFeeRow>> GetPendingAsync(string? term, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<PendingFeeRow>>("api/fees/pending" + ApiClient.Query(("term", term)), ct);

    public Task<IReadOnlyList<PaymentRow>> GetPaymentsAsync(int? studentId, PaymentMode? mode, DateTime? from, DateTime? to, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<PaymentRow>>(
            "api/payments" + ApiClient.Query(("studentId", studentId), ("mode", mode), ("from", from), ("to", to)), ct);

    public Task<IReadOnlyList<PaymentRow>> GetPaymentsForFeeAsync(int studentFeeId, CancellationToken ct = default) =>
        _api.GetAsync<IReadOnlyList<PaymentRow>>($"api/fees/{studentFeeId}/payments", ct);

    public async Task<PaymentResult> RecordPaymentAsync(PaymentInput input, CancellationToken ct = default)
    {
        try
        {
            return await _api.PostAsync<PaymentResult>("api/payments", input, ct);
        }
        catch (ApiException ex)
        {
            return PaymentResult.Fail(ex.Message);
        }
    }

    public async Task<PaymentResult> UpdatePaymentAsync(PaymentEditInput input, CancellationToken ct = default)
    {
        try
        {
            return await _api.PutAsync<PaymentResult>($"api/payments/{input.PaymentId}", input, ct);
        }
        catch (ApiException ex)
        {
            return PaymentResult.Fail(ex.Message);
        }
    }

    public Task<FeeReminderCheck> CheckFeeReminderAsync(int studentId, int month, int year, CancellationToken ct = default) =>
        _api.GetAsync<FeeReminderCheck>(
            "api/fees/reminders/check" + ApiClient.Query(("studentId", studentId), ("month", month), ("year", year)), ct);

    public Task RecordFeeReminderAsync(FeeReminderEntry entry, CancellationToken ct = default) =>
        _api.PostAsync("api/fees/reminders", entry, ct);
}
