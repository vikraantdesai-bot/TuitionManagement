using TuitionManagement.Models;
using TuitionManagement.Services.WhatsApp;

namespace TuitionManagement.Services.Sms;

public record FeeReminderResult(bool Success, string Status, string Detail, string Mobile, string Message);

public interface IFeeReminderService
{
    /// <summary>
    /// Verifies the monthly fee was generated and still has dues, sends the reminder over the
    /// requested channel, then stores the exact wording and outcome for that student/month.
    /// </summary>
    Task<FeeReminderResult> SendAsync(PendingFeeRow row, string channel, CancellationToken ct = default);

    string BuildMessage(string name, decimal amount, string period, string mobile);
}

/// <summary>
/// Orchestrates fee reminders in the app because the sending channel (device SIM or a gateway
/// reachable only from this device) is not available to the data layer / API.
/// </summary>
public class FeeReminderService : IFeeReminderService
{
    private readonly IFeeService _fees;
    private readonly ISmsService _sms;
    private readonly IWhatsAppService _wa;
    private readonly ISettingsService _settings;

    public FeeReminderService(IFeeService fees, ISmsService sms, IWhatsAppService wa, ISettingsService settings)
    {
        _fees = fees;
        _sms = sms;
        _wa = wa;
        _settings = settings;
    }

    public string BuildMessage(string name, decimal amount, string period, string mobile) =>
        _settings.SmsFeeReminderTemplate
            .Replace("{name}", name, StringComparison.OrdinalIgnoreCase)
            .Replace("{amount}", amount.ToString("0.##"), StringComparison.OrdinalIgnoreCase)
            .Replace("{period}", period, StringComparison.OrdinalIgnoreCase)
            .Replace("{mobile}", mobile, StringComparison.OrdinalIgnoreCase);

    public async Task<FeeReminderResult> SendAsync(PendingFeeRow row, string channel, CancellationToken ct = default)
    {
        var check = await _fees.CheckFeeReminderAsync(row.StudentId, row.FeeMonth, row.FeeYear, ct);
        var mobile = string.IsNullOrWhiteSpace(check.MobileNumber) ? row.MobileNumber : check.MobileNumber;
        var period = string.IsNullOrWhiteSpace(check.Period) ? row.Period : check.Period;
        var message = BuildMessage(check.StudentName, check.Outstanding, period, mobile);

        string status;
        string detail;

        if (!check.FeeGenerated)
        {
            status = SmsReminderStatus.FeesNotGenerated;
            detail = $"Fee for {period} has not been generated.";
        }
        else if (!check.HasDues)
        {
            status = SmsReminderStatus.NoDues;
            detail = $"No dues for {period}.";
        }
        else if (!IsChannelAvailable(channel))
        {
            status = SmsReminderStatus.NotConfigured;
            detail = channel == SmsReminderChannel.WhatsApp
                ? "WhatsApp gateway is not configured."
                : "SMS is not configured (no SIM card and no gateway).";
        }
        else
        {
            var result = channel == SmsReminderChannel.WhatsApp
                ? await _wa.SendAsync(mobile, message, ct)
                : await _sms.SendAsync(mobile, message, ct);
            status = result.Success ? SmsReminderStatus.Sent : SmsReminderStatus.Failed;
            detail = result.Detail;
        }

        await _fees.RecordFeeReminderAsync(new FeeReminderEntry
        {
            StudentId = row.StudentId,
            FeeMonth = row.FeeMonth,
            FeeYear = row.FeeYear,
            AmountDue = check.Outstanding,
            MobileNumber = mobile,
            Message = message,
            Channel = channel,
            Status = status,
            ErrorDetail = status == SmsReminderStatus.Sent ? null : detail,
            SentAtUtc = status == SmsReminderStatus.Sent ? DateTime.UtcNow : null
        }, ct);

        return new FeeReminderResult(status == SmsReminderStatus.Sent, status, detail, mobile, message);
    }

    private bool IsChannelAvailable(string channel)
    {
        if (channel == SmsReminderChannel.WhatsApp) return _wa.IsConfigured;
        return NativeSms.IsSupported || _sms.IsConfigured;
    }
}
