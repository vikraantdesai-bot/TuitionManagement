namespace TuitionManagement.Models;

public class Syllabus
{
    public int SyllabusId { get; set; }
    public string ClassName { get; set; } = string.Empty;
    public int SubjectId { get; set; }
    public string AcademicYear { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public Subject? Subject { get; set; }
    public ICollection<SyllabusChapter> Chapters { get; set; } = new List<SyllabusChapter>();
}

public class SyllabusChapter
{
    public int ChapterId { get; set; }
    public int SyllabusId { get; set; }
    public int ChapterNumber { get; set; }
    public string ChapterName { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }

    public Syllabus? Syllabus { get; set; }
    public ICollection<SyllabusTopic> Topics { get; set; } = new List<SyllabusTopic>();
}

public class SyllabusTopic
{
    public int TopicId { get; set; }
    public int ChapterId { get; set; }
    public string TopicName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DisplayOrder { get; set; }

    public SyllabusChapter? Chapter { get; set; }
    public ICollection<StudentTopicProgress> Progress { get; set; } = new List<StudentTopicProgress>();
}

public class StudentTopicProgress
{
    public int ProgressId { get; set; }
    public int StudentId { get; set; }
    public int TopicId { get; set; }
    public TopicStatus Status { get; set; } = TopicStatus.NotStarted;
    public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;
    public string? UpdatedBy { get; set; }

    public Student? Student { get; set; }
    public SyllabusTopic? Topic { get; set; }
}
