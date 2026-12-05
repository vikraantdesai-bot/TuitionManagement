namespace TuitionManagement.Models;

/// <summary>Outcome stored for one student/month reminder attempt.</summary>
public static class SmsReminderStatus
{
    public const string Sent = "Sent";
    public const string Failed = "Failed";
    public const string FeesNotGenerated = "FeesNotGenerated";
    public const string NoDues = "NoDues";
    public const string NotConfigured = "NotConfigured";
}

public static class SmsReminderChannel
{
    public const string Sms = "SMS";
    public const string WhatsApp = "WhatsApp";
}

/// <summary>
/// One reminder attempt per student per month. Keeps the exact wording that was sent
/// (or would have been sent), the channel, the gateway result and who triggered it.
/// </summary>
public class SmsReminder
{
    public int SmsReminderId { get; set; }
    public int StudentId { get; set; }
    public int FeeMonth { get; set; }
    public int FeeYear { get; set; }
    public int? StudentFeeId { get; set; }
    public decimal AmountDue { get; set; }
    public string MobileNumber { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Channel { get; set; } = SmsReminderChannel.Sms;
    public string Status { get; set; } = SmsReminderStatus.Failed;
    public string? ProviderMessageId { get; set; }
    public string? ErrorDetail { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public string? SentBy { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;

    public Student? Student { get; set; }
    public StudentFee? StudentFee { get; set; }
}
