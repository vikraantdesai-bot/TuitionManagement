using Microsoft.EntityFrameworkCore;
using TuitionManagement.Data;
using TuitionManagement.Models;

namespace TuitionManagement.Services;

public class ProgressService : IProgressService
{
    private readonly AppDbContext _db;
    private readonly ISessionService _session;

    public ProgressService(AppDbContext db, ISessionService session)
    {
        _db = db;
        _session = session;
    }

    private static double Percent(int completed, int total) => total == 0 ? 0 : Math.Round(completed * 100.0 / total, 1);

    public async Task<IReadOnlyList<SubjectProgressSummary>> GetSubjectProgressAsync(int studentId, CancellationToken ct = default)
    {
        var student = await _db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.StudentId == studentId, ct);
        if (student is null) return Array.Empty<SubjectProgressSummary>();

        var assigned = await _db.StudentSubjects.AsNoTracking()
            .Include(ss => ss.Subject)
            .Where(ss => ss.StudentId == studentId && ss.IsActive)
            .ToListAsync(ct);

        var result = new List<SubjectProgressSummary>();
        foreach (var a in assigned)
        {
            var syllabusId = await _db.Syllabus
                .Where(s => s.SubjectId == a.SubjectId && s.ClassName == student.ClassName && s.AcademicYear == student.AcademicYear)
                .Select(s => (int?)s.SyllabusId)
                .FirstOrDefaultAsync(ct);

            var summary = new SubjectProgressSummary
            {
                SubjectId = a.SubjectId,
                SubjectName = a.Subject?.SubjectName ?? "Unknown"
            };

            if (syllabusId.HasValue)
            {
                var topicIds = await _db.SyllabusTopics
                    .Where(t => t.Chapter!.SyllabusId == syllabusId.Value)
                    .Select(t => t.TopicId)
                    .ToListAsync(ct);

                var statuses = await _db.StudentTopicProgress
                    .Where(p => p.StudentId == studentId && topicIds.Contains(p.TopicId))
                    .ToDictionaryAsync(p => p.TopicId, p => p.Status, ct);

                summary.TotalTopics = topicIds.Count;
                foreach (var id in topicIds)
                {
                    var st = statuses.TryGetValue(id, out var s) ? s : TopicStatus.NotStarted;
                    if (st == TopicStatus.Completed) summary.Completed++;
                    else if (st == TopicStatus.InProgress || st == TopicStatus.Revision) summary.InProgress++;
                    else summary.Pending++;
                }
                summary.ProgressPercent = Percent(summary.Completed, summary.TotalTopics);
            }
            result.Add(summary);
        }
        return result;
    }

    public async Task<IReadOnlyList<ChapterProgressItem>> GetTopicTreeAsync(int studentId, int syllabusId, CancellationToken ct = default)
    {
        var chapters = await _db.SyllabusChapters.AsNoTracking()
            .Where(c => c.SyllabusId == syllabusId)
            .Include(c => c.Topics.OrderBy(t => t.DisplayOrder))
            .OrderBy(c => c.DisplayOrder).ThenBy(c => c.ChapterNumber)
            .ToListAsync(ct);

        var topicIds = chapters.SelectMany(c => c.Topics).Select(t => t.TopicId).ToList();
        var statuses = await _db.StudentTopicProgress
            .Where(p => p.StudentId == studentId && topicIds.Contains(p.TopicId))
            .ToDictionaryAsync(p => p.TopicId, p => p.Status, ct);

        return chapters.Select(c =>
        {
            var item = new ChapterProgressItem
            {
                ChapterId = c.ChapterId,
                ChapterNumber = c.ChapterNumber,
                ChapterName = c.ChapterName,
                Topics = c.Topics.Select(t => new TopicProgressItem
                {
                    TopicId = t.TopicId,
                    TopicName = t.TopicName,
                    Status = statuses.TryGetValue(t.TopicId, out var st) ? st : TopicStatus.NotStarted
                }).ToList()
            };
            item.ProgressPercent = Percent(item.Topics.Count(t => t.Status == TopicStatus.Completed), item.Topics.Count);
            return item;
        }).ToList();
    }

    public async Task SetTopicStatusAsync(int studentId, int topicId, TopicStatus status, CancellationToken ct = default)
    {
        var existing = await _db.StudentTopicProgress
            .FirstOrDefaultAsync(p => p.StudentId == studentId && p.TopicId == topicId, ct);

        if (existing is null)
        {
            _db.StudentTopicProgress.Add(new StudentTopicProgress
            {
                StudentId = studentId,
                TopicId = topicId,
                Status = status,
                UpdatedDate = DateTime.UtcNow,
                UpdatedBy = _session.CurrentUsername
            });
        }
        else
        {
            existing.Status = status;
            existing.UpdatedDate = DateTime.UtcNow;
            existing.UpdatedBy = _session.CurrentUsername;
        }
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<int>> GetSyllabusIdsForStudentAsync(int studentId, CancellationToken ct = default)
    {
        var student = await _db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.StudentId == studentId, ct);
        if (student is null) return Array.Empty<int>();

        var subjectIds = await _db.StudentSubjects
            .Where(ss => ss.StudentId == studentId && ss.IsActive)
            .Select(ss => ss.SubjectId)
            .ToListAsync(ct);

        return await _db.Syllabus
            .Where(s => subjectIds.Contains(s.SubjectId) && s.ClassName == student.ClassName && s.AcademicYear == student.AcademicYear)
            .Select(s => s.SyllabusId)
            .ToListAsync(ct);
    }
}
