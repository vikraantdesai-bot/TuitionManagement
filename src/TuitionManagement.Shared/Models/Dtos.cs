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
}

public class FeeRow
{
    public int StudentFeeId { get; set; }
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string AdmissionNumber { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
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
    public int TotalTopics { get; set; }
    public int Completed { get; set; }
    public int InProgress { get; set; }
    public int Pending { get; set; }
    public double ProgressPercent { get; set; }
}

public class TopicProgressItem
{
    public int TopicId { get; set; }
    public string TopicName { get; set; } = string.Empty;
    public TopicStatus Status { get; set; }
}

public class ChapterProgressItem
{
    public int ChapterId { get; set; }
    public int ChapterNumber { get; set; }
    public string ChapterName { get; set; } = string.Empty;
    public List<TopicProgressItem> Topics { get; set; } = new();
    public double ProgressPercent { get; set; }
}
