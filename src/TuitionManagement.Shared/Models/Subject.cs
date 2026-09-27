namespace TuitionManagement.Models;

public class Subject
{
    public int SubjectId { get; set; }
    public string SubjectCode { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string? ClassName { get; set; }
    public string? Description { get; set; }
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
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool IsActive { get; set; } = true;

    public Student? Student { get; set; }
    public Subject? Subject { get; set; }
}
