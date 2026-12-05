using Microsoft.EntityFrameworkCore;
using TuitionManagement.Data;
using TuitionManagement.Helpers;
using TuitionManagement.Models;

namespace TuitionManagement.Services;

public class SyllabusService : ISyllabusService
{
    private readonly AppDbContext _db;
    public SyllabusService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<Syllabus>> GetSyllabiAsync(string? className, int? subjectId, string? academicYear, CancellationToken ct = default)
    {
        var q = _db.Syllabus.AsNoTracking().Include(s => s.Subject).AsQueryable();
        if (!string.IsNullOrWhiteSpace(className)) q = q.Where(s => s.ClassName == className);
        if (subjectId.HasValue) q = q.Where(s => s.SubjectId == subjectId.Value);
        if (!string.IsNullOrWhiteSpace(academicYear)) q = q.Where(s => s.AcademicYear == academicYear);
        return await q.OrderBy(s => s.ClassName).ThenBy(s => s.Subject!.SubjectName).ToListAsync(ct);
    }

    public Task<Syllabus?> GetSyllabusTreeAsync(int syllabusId, CancellationToken ct = default) =>
        _db.Syllabus.AsNoTracking()
            .Include(s => s.Subject)
            .Include(s => s.Chapters.OrderBy(c => c.DisplayOrder).ThenBy(c => c.ChapterNumber))
                .ThenInclude(c => c.Topics.OrderBy(t => t.DisplayOrder))
            .FirstOrDefaultAsync(s => s.SyllabusId == syllabusId, ct);

    public async Task<ValidationResult> ValidateSyllabusAsync(Syllabus syllabus, bool isNew, CancellationToken ct = default)
    {
        var result = new ValidationResult();
        if (!Validators.IsRequired(syllabus.ClassName)) result.AddError(nameof(syllabus.ClassName), "Class is required.");
        if (syllabus.SubjectId <= 0) result.AddError(nameof(syllabus.SubjectId), "Subject is required.");
        if (!Validators.IsRequired(syllabus.AcademicYear)) result.AddError(nameof(syllabus.AcademicYear), "Academic year is required.");

        var dup = await _db.Syllabus.AnyAsync(s => s.SubjectId == syllabus.SubjectId && s.ClassName == syllabus.ClassName &&
                                                   s.AcademicYear == syllabus.AcademicYear && (isNew || s.SyllabusId != syllabus.SyllabusId), ct);
        if (dup) result.AddError(nameof(syllabus.AcademicYear), "A syllabus for this subject/class/year already exists.");
        return result;
    }

    public async Task<int> CreateSyllabusAsync(Syllabus syllabus, CancellationToken ct = default)
    {
        syllabus.CreatedDate = DateTime.UtcNow;
        _db.Syllabus.Add(syllabus);
        await _db.SaveChangesAsync(ct);
        return syllabus.SyllabusId;
    }

    public async Task<int> AddChapterAsync(int syllabusId, string name, int? order, CancellationToken ct = default)
    {
        var maxNumber = await _db.SyllabusChapters.Where(c => c.SyllabusId == syllabusId).Select(c => (int?)c.ChapterNumber).MaxAsync(ct) ?? 0;
        var maxOrder = await _db.SyllabusChapters.Where(c => c.SyllabusId == syllabusId).Select(c => (int?)c.DisplayOrder).MaxAsync(ct) ?? 0;
        var chapter = new SyllabusChapter
        {
            SyllabusId = syllabusId,
            ChapterName = name,
            ChapterNumber = maxNumber + 1,
            DisplayOrder = order ?? maxOrder + 1
        };
        _db.SyllabusChapters.Add(chapter);
        await _db.SaveChangesAsync(ct);
        return chapter.ChapterId;
    }

    /// <summary>Editing a chapter loads the stored row instead of attaching the caller's copy,
    /// so a detached chapter (with its topic graph) can never be written back wholesale.</summary>
    public async Task UpdateChapterAsync(int chapterId, string name, int chapterNumber, CancellationToken ct = default)
    {
        var trimmed = name.Trim();
        var chapter = await _db.SyllabusChapters.FirstOrDefaultAsync(c => c.ChapterId == chapterId, ct);
        if (chapter is null) return;
        if (chapter.ChapterName == trimmed && chapter.ChapterNumber == chapterNumber) return;

        chapter.ChapterName = trimmed;
        chapter.ChapterNumber = chapterNumber;
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteChapterAsync(int chapterId, CancellationToken ct = default)
    {
        var chapter = await _db.SyllabusChapters.FirstOrDefaultAsync(c => c.ChapterId == chapterId, ct);
        if (chapter is null) return;

        var syllabusId = chapter.SyllabusId;
        _db.SyllabusChapters.Remove(chapter);

        // The row is only deleted on SaveChanges, so the query still sees it and drops it by id.
        // Listing order is kept and the gaps close, so the remaining chapters become 1..N and
        // DisplayOrder is set to the same rank to keep "Chapter N" matching the Nth row shown.
        var orderedIds = await _db.SyllabusChapters
            .Where(c => c.SyllabusId == syllabusId && c.ChapterId != chapterId)
            .OrderBy(c => c.DisplayOrder).ThenBy(c => c.ChapterNumber).ThenBy(c => c.ChapterId)
            .Select(c => c.ChapterId)
            .ToListAsync(ct);

        using var transaction = await _db.Database.BeginTransactionAsync(ct);
        await _db.SaveChangesAsync(ct);
        await ApplyRanksAsync(syllabusId, orderedIds, ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>Writes 1..N over the chapters in the order given. UQ_SyllabusChapters_Number is
    /// enforced per statement rather than per transaction, so a straight pass aborts as soon as a
    /// rank lands on a number a not-yet-rewritten row still holds; parking every row at
    /// 1000000 + ChapterId first (a range no write path can put a real number in) leaves all the
    /// ranks free.</summary>
    private async Task ApplyRanksAsync(int syllabusId, IReadOnlyList<int> orderedChapterIds, CancellationToken ct)
    {
        if (orderedChapterIds.Count == 0) return;

        await _db.Database.ExecuteSqlAsync(
            $"UPDATE `SyllabusChapters` SET `ChapterNumber` = 1000000 + `ChapterId` WHERE `SyllabusId` = {syllabusId}", ct);

        for (var i = 0; i < orderedChapterIds.Count; i++)
        {
            var rank = i + 1;
            await _db.Database.ExecuteSqlAsync(
                $"UPDATE `SyllabusChapters` SET `ChapterNumber` = {rank}, `DisplayOrder` = {rank} WHERE `ChapterId` = {orderedChapterIds[i]}", ct);
        }
    }

    public async Task<int> AddTopicAsync(int chapterId, string name, string? description, int? order, CancellationToken ct = default)
    {
        var maxOrder = await _db.SyllabusTopics.Where(t => t.ChapterId == chapterId).Select(t => (int?)t.DisplayOrder).MaxAsync(ct) ?? 0;
        var topic = new SyllabusTopic
        {
            ChapterId = chapterId,
            TopicName = name,
            Description = description,
            DisplayOrder = order ?? maxOrder + 1
        };
        _db.SyllabusTopics.Add(topic);
        await _db.SaveChangesAsync(ct);
        return topic.TopicId;
    }

    public async Task UpdateTopicAsync(SyllabusTopic topic, CancellationToken ct = default)
    {
        _db.SyllabusTopics.Update(topic);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteTopicAsync(int topicId, CancellationToken ct = default)
    {
        var topic = await _db.SyllabusTopics.FirstOrDefaultAsync(t => t.TopicId == topicId, ct);
        if (topic is null) return;
        _db.SyllabusTopics.Remove(topic);
        await _db.SaveChangesAsync(ct);
    }
}
