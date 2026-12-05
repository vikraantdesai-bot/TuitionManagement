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

    /// <summary>
    /// A chapter can be closed out on its own, so a status marked on it is used as-is. With nothing
    /// marked yet it falls back to its topics: finished only when every one is completed, started as
    /// soon as any is in progress or under revision.
    /// </summary>
    private static TopicStatus EffectiveChapterStatus(TopicStatus? marked, IReadOnlyCollection<TopicStatus> topicStatuses)
    {
        if (marked.HasValue) return marked.Value;
        if (topicStatuses.Count == 0) return TopicStatus.NotStarted;
        if (topicStatuses.All(s => s == TopicStatus.Completed)) return TopicStatus.Completed;
        if (topicStatuses.Any(s => s is TopicStatus.InProgress or TopicStatus.Revision)) return TopicStatus.InProgress;
        return TopicStatus.NotStarted;
    }

    /// <summary>Completed means completed, however few topics were ticked; otherwise the topic ratio
    /// carries the detail, and a chapter with no topics listed reads as half done once started.</summary>
    private static double ChapterPercent(TopicStatus status, int completedTopics, int totalTopics)
    {
        if (status == TopicStatus.Completed) return 100;
        if (totalTopics > 0) return Percent(completedTopics, totalTopics);
        return status is TopicStatus.InProgress or TopicStatus.Revision ? 50 : 0;
    }

    /// <summary>
    /// Picks the syllabus for a subject, preferring an exact class+year match, then the same
    /// year in any class, then any syllabus for the subject. Without this a student whose class
    /// has no dedicated syllabus saw every subject as "0 of 0" even though the subject was assigned.
    /// </summary>
    private async Task<int?> ResolveSyllabusIdAsync(int subjectId, string? className, string? academicYear, CancellationToken ct)
    {
        var q = _db.Syllabus.AsNoTracking().Where(s => s.SubjectId == subjectId);

        if (!string.IsNullOrWhiteSpace(className) && !string.IsNullOrWhiteSpace(academicYear))
        {
            var exact = await q.Where(s => s.ClassName == className && s.AcademicYear == academicYear)
                .Select(s => (int?)s.SyllabusId).FirstOrDefaultAsync(ct);
            if (exact.HasValue) return exact;
        }

        if (!string.IsNullOrWhiteSpace(academicYear))
        {
            var byYear = await q.Where(s => s.AcademicYear == academicYear)
                .Select(s => (int?)s.SyllabusId).FirstOrDefaultAsync(ct);
            if (byYear.HasValue) return byYear;
        }

        return await q.Select(s => (int?)s.SyllabusId).FirstOrDefaultAsync(ct);
    }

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
            var syllabusId = await ResolveSyllabusIdAsync(a.SubjectId, student.ClassName, student.AcademicYear, ct);

            var summary = new SubjectProgressSummary
            {
                SubjectId = a.SubjectId,
                SubjectName = a.Subject?.SubjectName ?? "Unknown",
                SyllabusId = syllabusId
            };

            if (syllabusId.HasValue)
            {
                var topics = await _db.SyllabusTopics
                    .Where(t => t.Chapter!.SyllabusId == syllabusId.Value)
                    .Select(t => new { t.TopicId, t.ChapterId })
                    .ToListAsync(ct);

                var topicIds = topics.Select(t => t.TopicId).ToList();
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

                var chapterIds = await _db.SyllabusChapters
                    .Where(c => c.SyllabusId == syllabusId.Value)
                    .Select(c => c.ChapterId)
                    .ToListAsync(ct);

                var marked = await _db.StudentChapterProgress
                    .Where(p => p.StudentId == studentId && chapterIds.Contains(p.ChapterId))
                    .ToDictionaryAsync(p => p.ChapterId, p => p.Status, ct);

                summary.TotalChapters = chapterIds.Count;
                foreach (var chapterId in chapterIds)
                {
                    var topicStatuses = topics
                        .Where(t => t.ChapterId == chapterId)
                        .Select(t => statuses.TryGetValue(t.TopicId, out var s) ? s : TopicStatus.NotStarted)
                        .ToList();

                    var st = EffectiveChapterStatus(marked.TryGetValue(chapterId, out var m) ? m : null, topicStatuses);
                    if (st == TopicStatus.Completed) summary.ChaptersCompleted++;
                    else if (st == TopicStatus.InProgress || st == TopicStatus.Revision) summary.ChaptersInProgress++;
                    else summary.ChaptersPending++;
                }

                summary.ProgressPercent = summary.TotalChapters > 0
                    ? Percent(summary.ChaptersCompleted, summary.TotalChapters)
                    : Percent(summary.Completed, summary.TotalTopics);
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
        var progresses = await _db.StudentTopicProgress.AsNoTracking()
            .Where(p => p.StudentId == studentId && topicIds.Contains(p.TopicId))
            .ToDictionaryAsync(p => p.TopicId, p => p, ct);

        var chapterIds = chapters.Select(c => c.ChapterId).ToList();
        var chapterProgresses = await _db.StudentChapterProgress.AsNoTracking()
            .Where(p => p.StudentId == studentId && chapterIds.Contains(p.ChapterId))
            .ToDictionaryAsync(p => p.ChapterId, p => p, ct);

        return chapters.Select(c =>
        {
            chapterProgresses.TryGetValue(c.ChapterId, out var cp);
            var item = new ChapterProgressItem
            {
                ChapterId = c.ChapterId,
                ChapterNumber = c.ChapterNumber,
                ChapterName = c.ChapterName,
                Remarks = cp?.Remarks,
                Topics = c.Topics.Select(t =>
                {
                    progresses.TryGetValue(t.TopicId, out var p);
                    return new TopicProgressItem
                    {
                        TopicId = t.TopicId,
                        TopicName = t.TopicName,
                        Status = p?.Status ?? TopicStatus.NotStarted,
                        Remarks = p?.Remarks
                    };
                }).ToList()
            };
            item.Status = EffectiveChapterStatus(cp?.Status, item.Topics.Select(t => t.Status).ToList());
            item.ProgressPercent = ChapterPercent(item.Status, item.Topics.Count(t => t.Status == TopicStatus.Completed), item.Topics.Count);
            return item;
        }).ToList();
    }

    public async Task SetTopicStatusAsync(int studentId, int topicId, TopicStatus status, string? remarks, CancellationToken ct = default)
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
                Remarks = remarks,
                UpdatedDate = DateTime.UtcNow,
                UpdatedBy = _session.CurrentUsername
            });
        }
        else
        {
            existing.Status = status;
            existing.Remarks = remarks;
            existing.UpdatedDate = DateTime.UtcNow;
            existing.UpdatedBy = _session.CurrentUsername;
        }
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Marks the chapter itself. Topic rows are left untouched, so the detail already recorded under
    /// a chapter stays visible when the chapter is closed out in one go.
    /// </summary>
    public async Task SetChapterStatusAsync(int studentId, int chapterId, TopicStatus status, string? remarks, CancellationToken ct = default)
    {
        var existing = await _db.StudentChapterProgress
            .FirstOrDefaultAsync(p => p.StudentId == studentId && p.ChapterId == chapterId, ct);

        if (existing is null)
        {
            _db.StudentChapterProgress.Add(new StudentChapterProgress
            {
                StudentId = studentId,
                ChapterId = chapterId,
                Status = status,
                Remarks = remarks,
                UpdatedDate = DateTime.UtcNow,
                UpdatedBy = _session.CurrentUsername
            });
        }
        else
        {
            existing.Status = status;
            existing.Remarks = remarks;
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

        var ids = new List<int>();
        foreach (var subjectId in subjectIds)
        {
            var syllabusId = await ResolveSyllabusIdAsync(subjectId, student.ClassName, student.AcademicYear, ct);
            if (syllabusId.HasValue) ids.Add(syllabusId.Value);
        }
        return ids;
    }
}
