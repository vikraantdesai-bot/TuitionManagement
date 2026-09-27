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
    Task<PaymentResult> RecordPaymentAsync(PaymentInput input, CancellationToken ct = default);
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
    Task UpdateChapterAsync(SyllabusChapter chapter, CancellationToken ct = default);
    Task DeleteChapterAsync(int chapterId, CancellationToken ct = default);
    Task<int> AddTopicAsync(int chapterId, string name, string? description, int? order, CancellationToken ct = default);
    Task UpdateTopicAsync(SyllabusTopic topic, CancellationToken ct = default);
    Task DeleteTopicAsync(int topicId, CancellationToken ct = default);
}

public interface IProgressService
{
    Task<IReadOnlyList<SubjectProgressSummary>> GetSubjectProgressAsync(int studentId, CancellationToken ct = default);
    Task<IReadOnlyList<ChapterProgressItem>> GetTopicTreeAsync(int studentId, int syllabusId, CancellationToken ct = default);
    Task SetTopicStatusAsync(int studentId, int topicId, TopicStatus status, CancellationToken ct = default);
    Task<IReadOnlyList<int>> GetSyllabusIdsForStudentAsync(int studentId, CancellationToken ct = default);
}

public interface IDashboardService
{
    Task<DashboardStats> GetStatsAsync(int newAdmissionWithinDays = 30, CancellationToken ct = default);
}

public interface IReportService
{
    Task<IReadOnlyList<StudentReportRow>> GetStudentReportAsync(string? className, StudentStatus? status, CancellationToken ct = default);
    Task<IReadOnlyList<FeeRow>> GetFeeReportAsync(int? month, int? year, PaymentStatus? status, CancellationToken ct = default);
    Task<IReadOnlyList<OutstandingReportRow>> GetOutstandingReportAsync(CancellationToken ct = default);
    Task<IReadOnlyList<SyllabusProgressReportRow>> GetSyllabusProgressReportAsync(string? className, CancellationToken ct = default);
}
