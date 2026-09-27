using Microsoft.EntityFrameworkCore;
using TuitionManagement.Data;
using TuitionManagement.Helpers;
using TuitionManagement.Models;

namespace TuitionManagement.Services;

public class SubjectService : ISubjectService
{
    private readonly AppDbContext _db;
    public SubjectService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<Subject>> SearchAsync(string? term, string? className, bool? isActive, CancellationToken ct = default)
    {
        var q = _db.Subjects.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(term))
        {
            var t = term.Trim();
            q = q.Where(s => EF.Functions.Like(s.SubjectName, $"%{t}%") || EF.Functions.Like(s.SubjectCode, $"%{t}%"));
        }
        if (!string.IsNullOrWhiteSpace(className)) q = q.Where(s => s.ClassName == className);
        if (isActive.HasValue) q = q.Where(s => s.IsActive == isActive.Value);
        return await q.OrderBy(s => s.SubjectName).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Subject>> GetActiveAsync(CancellationToken ct = default) =>
        await _db.Subjects.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.SubjectName).ToListAsync(ct);

    public Task<Subject?> GetAsync(int subjectId, CancellationToken ct = default) =>
        _db.Subjects.FirstOrDefaultAsync(s => s.SubjectId == subjectId, ct);

    public async Task<ValidationResult> ValidateAsync(Subject subject, bool isNew, CancellationToken ct = default)
    {
        var result = new ValidationResult();
        if (!Validators.IsRequired(subject.SubjectName))
            result.AddError(nameof(subject.SubjectName), "Subject name is required.");
        if (!Validators.IsRequired(subject.SubjectCode))
            result.AddError(nameof(subject.SubjectCode), "Subject code is required.");

        var dupName = await _db.Subjects.AnyAsync(s => s.SubjectName == subject.SubjectName && (isNew || s.SubjectId != subject.SubjectId), ct);
        if (dupName) result.AddError(nameof(subject.SubjectName), "A subject with this name already exists.");

        var dupCode = await _db.Subjects.AnyAsync(s => s.SubjectCode == subject.SubjectCode && (isNew || s.SubjectId != subject.SubjectId), ct);
        if (dupCode) result.AddError(nameof(subject.SubjectCode), "A subject with this code already exists.");

        return result;
    }

    public async Task<int> CreateAsync(Subject subject, CancellationToken ct = default)
    {
        subject.CreatedDate = DateTime.UtcNow;
        subject.IsActive = true;
        _db.Subjects.Add(subject);
        await _db.SaveChangesAsync(ct);
        return subject.SubjectId;
    }

    public async Task UpdateAsync(Subject subject, CancellationToken ct = default)
    {
        _db.Subjects.Update(subject);
        await _db.SaveChangesAsync(ct);
    }

    public async Task SetActiveAsync(int subjectId, bool isActive, CancellationToken ct = default)
    {
        var subject = await _db.Subjects.FirstOrDefaultAsync(s => s.SubjectId == subjectId, ct);
        if (subject is null) return;
        subject.IsActive = isActive;
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int subjectId, CancellationToken ct = default)
    {
        var subject = await _db.Subjects.FirstOrDefaultAsync(s => s.SubjectId == subjectId, ct);
        if (subject is null) return;
        _db.Subjects.Remove(subject);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<StudentSubject>> GetStudentSubjectsAsync(int studentId, CancellationToken ct = default) =>
        await _db.StudentSubjects.AsNoTracking()
            .Include(ss => ss.Subject)
            .Where(ss => ss.StudentId == studentId && ss.IsActive)
            .ToListAsync(ct);

    public Task<bool> IsAssignedAsync(int studentId, int subjectId, string? academicYear, CancellationToken ct = default) =>
        _db.StudentSubjects.AnyAsync(ss => ss.StudentId == studentId && ss.SubjectId == subjectId && ss.AcademicYear == academicYear, ct);

    public async Task AssignAsync(int studentId, int subjectId, string? academicYear, CancellationToken ct = default)
    {
        if (await IsAssignedAsync(studentId, subjectId, academicYear, ct)) return;
        _db.StudentSubjects.Add(new StudentSubject
        {
            StudentId = studentId,
            SubjectId = subjectId,
            AcademicYear = academicYear,
            StartDate = DateTime.UtcNow.Date,
            IsActive = true
        });
        await _db.SaveChangesAsync(ct);
    }

    public async Task UnassignAsync(int studentSubjectId, CancellationToken ct = default)
    {
        var mapping = await _db.StudentSubjects.FirstOrDefaultAsync(ss => ss.StudentSubjectId == studentSubjectId, ct);
        if (mapping is null) return;
        mapping.IsActive = false;
        mapping.EndDate = DateTime.UtcNow.Date;
        await _db.SaveChangesAsync(ct);
    }
}
