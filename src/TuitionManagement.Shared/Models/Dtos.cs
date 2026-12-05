using TuitionManagement.Models;

namespace TuitionManagement.Models;

public class PendingFeeRow
{
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string AdmissionNumber { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public int FeeMonth { get; set; }
    public int FeeYear { get; set; }
    public string Period { get; set; } = string.Empty;
    public decimal ExpectedFee { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal Outstanding { get; set; }
    public int DaysPending { get; set; }
    public string ReminderStatus { get; set; } = string.Empty;
    public string ReminderChannel { get; set; } = string.Empty;
    public DateTime? ReminderSentAt { get; set; }

    public string ReminderLabel => ReminderStatus switch
    {
        SmsReminderStatus.Sent => $"Sent {ReminderSentAt?.ToLocalTime():dd MMM}".TrimEnd(),
        SmsReminderStatus.FeesNotGenerated => "Not sent - fee not generated",
        SmsReminderStatus.NoDues => "Not sent - no dues",
        SmsReminderStatus.NotConfigured => "Not sent - not configured",
        SmsReminderStatus.Failed => "Failed",
        _ => "Not sent"
    };
}

public class FeeRow
{
    public int StudentFeeId { get; set; }
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string AdmissionNumber { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public int FeeMonth { get; set; }
    public int FeeYear { get; set; }
    public string Period { get; set; } = string.Empty;
    public decimal ExpectedFee { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal Balance { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
}

public class PaymentRow
{
    public int PaymentId { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string Period { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime PaymentDate { get; set; }
    public PaymentMode PaymentMode { get; set; }
    public string? TransactionReference { get; set; }
    public string? Remarks { get; set; }
}

public class StudentReportRow
{
    public string StudentName { get; set; } = string.Empty;
    public string AdmissionNumber { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string Subjects { get; set; } = string.Empty;
    public StudentStatus Status { get; set; }
    public string MobileNumber { get; set; } = string.Empty;
}

public class OutstandingReportRow
{
    public string StudentName { get; set; } = string.Empty;
    public string AdmissionNumber { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public decimal Outstanding { get; set; }
}

public class SyllabusProgressReportRow
{
    public string StudentName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public int TotalTopics { get; set; }
    public int Completed { get; set; }
    public int InProgress { get; set; }
    public int Pending { get; set; }
    public double ProgressPercent { get; set; }
}

public class AttendanceRow
{
    public int AttendanceId { get; set; }
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string AdmissionNumber { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public DateTime AttendanceDate { get; set; }
    public AttendanceStatus? Status { get; set; }
    public string? Note { get; set; }
    public string? MarkedBy { get; set; }

    public bool IsMarked => Status.HasValue;

    public string StatusLabel => Status?.ToString() ?? "Not marked";
}

/// <summary>
/// One student's attendance across a month: a mark per day plus the totals.
/// <see cref="DayMarks"/> is indexed by day of month (index 0 = day 1) so the register
/// sheet and the grid render straight from it.
/// </summary>
public class AttendanceMonthRow
{
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string AdmissionNumber { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;

    public List<string> DayMarks { get; set; } = new();

    public int Present { get; set; }
    public int Absent { get; set; }
    public int Late { get; set; }
    public int Leave { get; set; }

    /// <summary>Days that carry any mark.</summary>
    public int Marked => Present + Absent + Late + Leave;

    /// <summary>Present and late count as attending.</summary>
    public double Percent => Marked == 0 ? 0 : Math.Round((Present + Late) * 100.0 / Marked, 1);

    public string MarkFor(int day) =>
        day >= 1 && day <= DayMarks.Count ? DayMarks[day - 1] : string.Empty;
}

public class DashboardStats
{
    public int TotalStudents { get; set; }
    public int ActiveStudents { get; set; }
    public int InactiveStudents { get; set; }
    public int NewAdmissions { get; set; }

    public decimal CurrentMonthExpected { get; set; }
    public decimal CurrentMonthPaid { get; set; }
    public decimal CurrentMonthPending { get; set; }
    public decimal TotalOutstanding { get; set; }

    public int TotalSubjects { get; set; }
    public int CompletedTopics { get; set; }
    public int TopicsInProgress { get; set; }
    public int TopicsPending { get; set; }
}

public class SubjectProgressSummary
{
    public int SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;

    /// <summary>The syllabus these counters come from, so the tree shown for the subject is the
    /// same one that was counted rather than a second, possibly different, lookup.</summary>
    public int? SyllabusId { get; set; }

    public int TotalTopics { get; set; }
    public int Completed { get; set; }
    public int InProgress { get; set; }
    public int Pending { get; set; }

    public int TotalChapters { get; set; }
    public int ChaptersCompleted { get; set; }
    public int ChaptersInProgress { get; set; }
    public int ChaptersPending { get; set; }

    /// <summary>Chapter counts whenever the syllabus has chapters, otherwise topic counts, so a
    /// subject whose topics are never listed still reports real progress.</summary>
    public double ProgressPercent { get; set; }

    /// <summary>Counter line for the UI, worded for the unit it is actually counting.</summary>
    public string ProgressLine => TotalChapters > 0
        ? $"Chapters — Completed {ChaptersCompleted} • In progress {ChaptersInProgress} • Pending {ChaptersPending} of {TotalChapters}"
        : $"Topics — Completed {Completed} • In progress {InProgress} • Pending {Pending} of {TotalTopics}";
}

public class TopicProgressItem
{
    public int TopicId { get; set; }
    public string TopicName { get; set; } = string.Empty;
    public TopicStatus Status { get; set; }
    public string? Remarks { get; set; }
}

public class ChapterProgressItem
{
    public int ChapterId { get; set; }
    public int ChapterNumber { get; set; }
    public string ChapterName { get; set; } = string.Empty;
    public List<TopicProgressItem> Topics { get; set; } = new();

    /// <summary>Status marked on the chapter itself, or read off its topics when nothing is marked yet.</summary>
    public TopicStatus Status { get; set; }
    public string? Remarks { get; set; }
    public double ProgressPercent { get; set; }
}
