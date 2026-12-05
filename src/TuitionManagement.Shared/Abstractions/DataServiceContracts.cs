using TuitionManagement.Models;

namespace TuitionManagement.Services;

// Service contracts shared by both data layers:
//   * desktop  (Windows)  -> EF Core implementations, TuitionManagement.Data
//   * mobile   (Android/iOS) -> HTTP implementations, TuitionManagement/ Services/Api
// Namespaces are intentionally kept as TuitionManagement.Services so ViewModels
// do not need to change regardless of which implementation is registered.

public interface ISessionService
{
    User? CurrentUser { get; }
    bool IsAuthenticated { get; }
    string CurrentUsername { get; }
    void SignIn(User user);
    void SignOut();
    event Action? SessionChanged;
}

public interface IAuthService
{
    Task<AuthResult> AuthenticateAsync(string username, string password, CancellationToken ct = default);
    Task<(bool Success, string? Error)> ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken ct = default);
    Task<(bool Success, string Detail)> TestConnectionAsync(CancellationToken ct = default);
}

public record AuthResult(bool Success, string? Error, User? User)
{
    public static AuthResult Fail(string error) => new(false, error, null);
    public static AuthResult Ok(User user) => new(true, null, user);
}

/// <summary>Credentials returned by the API when a login succeeds.</summary>
public record LoginResponse(string Token, DateTime ExpiresUtc, User User);

public interface IStudentService
{
    Task<IReadOnlyList<Student>> SearchAsync(string? term, StudentStatus? status, string? className, bool includeInactive, CancellationToken ct = default);
    Task<Student?> GetAsync(int studentId, CancellationToken ct = default);
    Task<Student?> GetWithDetailsAsync(int studentId, CancellationToken ct = default);
    Task<Helpers.ValidationResult> ValidateAsync(Student student, bool isNew, CancellationToken ct = default);
    Task<int> CreateAsync(Student student, CancellationToken ct = default);
    Task UpdateAsync(Student student, CancellationToken ct = default);
    Task DeactivateAsync(int studentId, CancellationToken ct = default);
    Task<string> GetNextAdmissionNumberAsync(CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetClassNamesAsync(CancellationToken ct = default);
}

public interface ISubjectService
{
    Task<IReadOnlyList<Subject>> SearchAsync(string? term, string? className, bool? isActive, CancellationToken ct = default);
    Task<IReadOnlyList<Subject>> GetActiveAsync(CancellationToken ct = default);
    Task<Subject?> GetAsync(int subjectId, CancellationToken ct = default);
    Task<Helpers.ValidationResult> ValidateAsync(Subject subject, bool isNew, CancellationToken ct = default);
    Task<int> CreateAsync(Subject subject, CancellationToken ct = default);
    Task UpdateAsync(Subject subject, CancellationToken ct = default);
    Task SetActiveAsync(int subjectId, bool isActive, CancellationToken ct = default);
    Task DeleteAsync(int subjectId, CancellationToken ct = default);
    Task<IReadOnlyList<StudentSubject>> GetStudentSubjectsAsync(int studentId, CancellationToken ct = default);
    Task<bool> IsAssignedAsync(int studentId, int subjectId, string? academicYear, CancellationToken ct = default);
    /// <summary>Enrols the student; <paramref name="fee"/> overrides the subject's fee for this student only (null clears the override).</summary>
    Task AssignAsync(int studentId, int subjectId, string? academicYear, decimal? fee = null, CancellationToken ct = default);
    Task UnassignAsync(int studentSubjectId, CancellationToken ct = default);
}

public interface IFeeService
{
    Task<FeeRow?> GetOrCreateMonthlyFeeAsync(int studentId, int month, int year, CancellationToken ct = default);
    Task<int> GenerateMonthlyFeesForAllAsync(int month, int year, CancellationToken ct = default);
    Task<IReadOnlyList<FeeRow>> GetFeeGridAsync(int month, int year, string? term, string? className, CancellationToken ct = default);
    Task<IReadOnlyList<FeeRow>> GetStudentHistoryAsync(int studentId, CancellationToken ct = default);
    Task<IReadOnlyList<PendingFeeRow>> GetPendingAsync(string? term, CancellationToken ct = default);
    Task<IReadOnlyList<PaymentRow>> GetPaymentsAsync(int? studentId, PaymentMode? mode, DateTime? from, DateTime? to, CancellationToken ct = default);
    Task<IReadOnlyList<PaymentRow>> GetPaymentsForFeeAsync(int studentFeeId, CancellationToken ct = default);
    Task<PaymentResult> RecordPaymentAsync(PaymentInput input, CancellationToken ct = default);
    Task<PaymentResult> UpdatePaymentAsync(PaymentEditInput input, CancellationToken ct = default);
    Task<FeeReminderCheck> CheckFeeReminderAsync(int studentId, int month, int year, CancellationToken ct = default);
    Task RecordFeeReminderAsync(FeeReminderEntry entry, CancellationToken ct = default);
}

/// <summary>What the data layer knows before a reminder is sent: has the monthly fee been generated, are there dues, and what was the last attempt.</summary>
public record FeeReminderCheck(
    bool FeeGenerated,
    bool HasDues,
    string StudentName,
    string GuardianName,
    string MobileNumber,
    string Period,
    decimal Outstanding,
    string ExistingStatus,
    DateTime? ExistingSentAtUtc);

/// <summary>Result of one reminder attempt, stored per student/month.</summary>
public class FeeReminderEntry
{
    public int StudentId { get; set; }
    public int FeeMonth { get; set; }
    public int FeeYear { get; set; }
    public decimal AmountDue { get; set; }
    public string MobileNumber { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Channel { get; set; } = SmsReminderChannel.Sms;
    public string Status { get; set; } = SmsReminderStatus.Failed;
    public string? ProviderMessageId { get; set; }
    public string? ErrorDetail { get; set; }
    public DateTime? SentAtUtc { get; set; }
}

public class PaymentInput
{
    public int StudentFeeId { get; set; }
    public decimal Amount { get; set; }
    public DateTime PaymentDate { get; set; } = DateTime.UtcNow.Date;
    public PaymentMode PaymentMode { get; set; } = PaymentMode.Cash;
    public string? TransactionReference { get; set; }
    public string? Remarks { get; set; }
    public bool AllowAdvance { get; set; }
}

/// <summary>Edits an already-recorded payment; the parent fee's collected total is re-derived.</summary>
public class PaymentEditInput
{
    public int PaymentId { get; set; }
    public decimal Amount { get; set; }
    public DateTime PaymentDate { get; set; } = DateTime.UtcNow.Date;
    public PaymentMode PaymentMode { get; set; } = PaymentMode.Cash;
    public string? TransactionReference { get; set; }
    public string? Remarks { get; set; }
    public bool AllowAdvance { get; set; }
}

public record PaymentResult(bool Success, string? Error, string? ReceiptNumber)
{
    public static PaymentResult Fail(string error) => new(false, error, null);
    public static PaymentResult Ok(string receipt) => new(true, null, receipt);
}

public interface ISyllabusService
{
    Task<IReadOnlyList<Syllabus>> GetSyllabiAsync(string? className, int? subjectId, string? academicYear, CancellationToken ct = default);
    Task<Syllabus?> GetSyllabusTreeAsync(int syllabusId, CancellationToken ct = default);
    Task<int> CreateSyllabusAsync(Syllabus syllabus, CancellationToken ct = default);
    Task<Helpers.ValidationResult> ValidateSyllabusAsync(Syllabus syllabus, bool isNew, CancellationToken ct = default);
    Task<int> AddChapterAsync(int syllabusId, string name, int? order, CancellationToken ct = default);
    Task UpdateChapterAsync(int chapterId, string name, int chapterNumber, CancellationToken ct = default);
    Task DeleteChapterAsync(int chapterId, CancellationToken ct = default);
    Task<int> AddTopicAsync(int chapterId, string name, string? description, int? order, CancellationToken ct = default);
    Task UpdateTopicAsync(SyllabusTopic topic, CancellationToken ct = default);
    Task DeleteTopicAsync(int topicId, CancellationToken ct = default);
}

public interface IProgressService
{
    Task<IReadOnlyList<SubjectProgressSummary>> GetSubjectProgressAsync(int studentId, CancellationToken ct = default);
    Task<IReadOnlyList<ChapterProgressItem>> GetTopicTreeAsync(int studentId, int syllabusId, CancellationToken ct = default);
    Task SetTopicStatusAsync(int studentId, int topicId, TopicStatus status, string? remarks, CancellationToken ct = default);
    Task SetChapterStatusAsync(int studentId, int chapterId, TopicStatus status, string? remarks, CancellationToken ct = default);
    Task<IReadOnlyList<int>> GetSyllabusIdsForStudentAsync(int studentId, CancellationToken ct = default);
}

/// <summary>
/// Daily attendance register. Marking attendance is record-only: it never feeds into
/// fee generation or the outstanding calculations.
/// </summary>
public interface IAttendanceService
{
    /// <summary>
    /// The register for one day: every active student in scope (optionally one class) with
    /// the status stored for that day, or null when it has not been marked yet.
    /// </summary>
    Task<IReadOnlyList<AttendanceRow>> GetDayAsync(DateTime date, string? className, CancellationToken ct = default);

    /// <summary>Creates or replaces the marks for one day and returns how many were stored.</summary>
    Task<int> SaveDayAsync(DateTime date, IEnumerable<AttendanceEntry> entries, CancellationToken ct = default);

    /// <summary>
    /// One row per active student in scope with a mark for every day of the month, which is
    /// both the report grid and the class-wise register sheet.
    /// </summary>
    Task<IReadOnlyList<AttendanceMonthRow>> GetMonthAsync(int year, int month, string? className, int? studentId, CancellationToken ct = default);

    /// <summary>A student's marked days, newest first.</summary>
    Task<IReadOnlyList<AttendanceRow>> GetRecentAsync(int studentId, int take, CancellationToken ct = default);
}

/// <summary>One student's mark for a day, as submitted by the register screen.</summary>
public class AttendanceEntry
{
    public int StudentId { get; set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;
    public string? Note { get; set; }
}

public interface IDashboardService
{
    Task<DashboardStats> GetStatsAsync(int newAdmissionWithinDays = 30, CancellationToken ct = default);
}

/// <summary>
/// Full logical backup of the MySQL database: table structures with all their rows, views,
/// stored procedures, functions and triggers, as one restorable .sql script.
/// </summary>
public interface IBackupService
{
    Task<DatabaseBackup> CreateBackupAsync(CancellationToken ct = default);
}

/// <summary>A finished backup: the script plus a summary of what it contains.</summary>
public class DatabaseBackup
{
    public string FileName { get; set; } = string.Empty;
    public byte[] Content { get; set; } = [];
    public int Tables { get; set; }
    public long Rows { get; set; }
    public int Views { get; set; }
    public int Procedures { get; set; }
    public int Functions { get; set; }
    public int Triggers { get; set; }

    public string Summary =>
        $"{Tables} tables ({Rows:N0} rows), {Views} views, {Procedures} procedures, {Functions} functions, {Triggers} triggers";
}

public interface IReportService
{
    Task<IReadOnlyList<StudentReportRow>> GetStudentReportAsync(string? className, StudentStatus? status, CancellationToken ct = default);
    Task<IReadOnlyList<FeeRow>> GetFeeReportAsync(int? month, int? year, PaymentStatus? status, CancellationToken ct = default);
    Task<IReadOnlyList<OutstandingReportRow>> GetOutstandingReportAsync(CancellationToken ct = default);
    Task<IReadOnlyList<SyllabusProgressReportRow>> GetSyllabusProgressReportAsync(string? className, CancellationToken ct = default);
}
