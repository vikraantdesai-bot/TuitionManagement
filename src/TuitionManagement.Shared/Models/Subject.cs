using System.ComponentModel.DataAnnotations.Schema;

namespace TuitionManagement.Models;

public class Subject
{
    public int SubjectId { get; set; }
    public string SubjectCode { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string? ClassName { get; set; }
    public SubjectBoard Board { get; set; } = SubjectBoard.CBSE;
    public string? Description { get; set; }
    public decimal Fee { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public ICollection<StudentSubject> StudentSubjects { get; set; } = new List<StudentSubject>();
    public ICollection<Syllabus> Syllabi { get; set; } = new List<Syllabus>();
}

public class StudentSubject
{
    public int StudentSubjectId { get; set; }
    public int StudentId { get; set; }
    public int SubjectId { get; set; }
    public string? AcademicYear { get; set; }
    /// <summary>Per-student monthly fee override; null means the subject's standard fee applies.</summary>
    public decimal? Fee { get; set; }

    [NotMapped]
    public decimal EffectiveFee => Fee ?? Subject?.Fee ?? 0;

    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool IsActive { get; set; } = true;

    public Student? Student { get; set; }
    public Subject? Subject { get; set; }
}
