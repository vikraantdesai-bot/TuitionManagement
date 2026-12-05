namespace TuitionManagement.Models;

public class Student
{
    public int StudentId { get; set; }
    public string AdmissionNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public DateTime? DateOfBirth { get; set; }
    public Gender? Gender { get; set; }
    public string? GuardianName { get; set; }
    public string MobileNumber { get; set; } = string.Empty;
    public string? AlternateMobileNumber { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? SchoolName { get; set; }
    public string ClassName { get; set; } = string.Empty;
    public string? AcademicYear { get; set; }
    public DateTime AdmissionDate { get; set; } = DateTime.UtcNow.Date;
    public decimal MonthlyFee { get; set; }
    public StudentStatus Status { get; set; } = StudentStatus.Active;
    public string? Remarks { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public string? CreatedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public string? ModifiedBy { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<StudentSubject> StudentSubjects { get; set; } = new List<StudentSubject>();
    public ICollection<StudentFee> StudentFees { get; set; } = new List<StudentFee>();
    public ICollection<FeePayment> FeePayments { get; set; } = new List<FeePayment>();
    public ICollection<StudentTopicProgress> TopicProgress { get; set; } = new List<StudentTopicProgress>();
    public ICollection<StudentChapterProgress> ChapterProgress { get; set; } = new List<StudentChapterProgress>();
}
