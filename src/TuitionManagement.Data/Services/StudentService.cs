using Microsoft.EntityFrameworkCore;
using TuitionManagement.Data;
using TuitionManagement.Helpers;
using TuitionManagement.Models;

namespace TuitionManagement.Services;

public class StudentService : IStudentService
{
    private readonly AppDbContext _db;
    private readonly ISessionService _session;

    public StudentService(AppDbContext db, ISessionService session)
    {
        _db = db;
        _session = session;
    }

    public async Task<IReadOnlyList<Student>> SearchAsync(string? term, StudentStatus? status, string? className, bool includeInactive, CancellationToken ct = default)
    {
        var q = _db.Students.AsNoTracking();
        if (!includeInactive) q = q.Where(s => s.IsActive);

        if (!string.IsNullOrWhiteSpace(term))
        {
            var t = term.Trim();
            q = q.Where(s =>
                EF.Functions.Like(s.FullName, $"%{t}%") ||
                EF.Functions.Like(s.AdmissionNumber, $"%{t}%") ||
                EF.Functions.Like(s.MobileNumber, $"%{t}%") ||
                EF.Functions.Like(s.ClassName, $"%{t}%"));
        }
        if (status.HasValue) q = q.Where(s => s.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(className)) q = q.Where(s => s.ClassName == className);

        return await q.OrderBy(s => s.FullName).ToListAsync(ct);
    }

    public Task<Student?> GetAsync(int studentId, CancellationToken ct = default) =>
        _db.Students.FirstOrDefaultAsync(s => s.StudentId == studentId, ct);

    public Task<Student?> GetWithDetailsAsync(int studentId, CancellationToken ct = default) =>
        _db.Students.AsNoTracking()
            .Include(s => s.StudentSubjects).ThenInclude(ss => ss.Subject)
            .Include(s => s.StudentFees.OrderByDescending(f => f.FeeYear).ThenByDescending(f => f.FeeMonth))
            .FirstOrDefaultAsync(s => s.StudentId == studentId, ct);

    public async Task<ValidationResult> ValidateAsync(Student student, bool isNew, CancellationToken ct = default)
    {
        var result = new ValidationResult();

        if (!Validators.IsRequired(student.FullName))
            result.AddError(nameof(student.FullName), "Student name is required.");
        if (!Validators.IsRequired(student.AdmissionNumber))
            result.AddError(nameof(student.AdmissionNumber), "Admission number is required.");
        if (!Validators.IsRequired(student.ClassName))
            result.AddError(nameof(student.ClassName), "Class is required.");
        if (!Validators.IsRequired(student.MobileNumber))
            result.AddError(nameof(student.MobileNumber), "Mobile number is required.");
        else if (!Validators.IsValidMobile(student.MobileNumber))
            result.AddError(nameof(student.MobileNumber), "Enter a valid mobile number.");
        if (!string.IsNullOrWhiteSpace(student.AlternateMobileNumber) && !Validators.IsValidMobile(student.AlternateMobileNumber))
            result.AddError(nameof(student.AlternateMobileNumber), "Enter a valid alternate mobile number.");
        if (!string.IsNullOrWhiteSpace(student.Email) && !Validators.IsValidEmail(student.Email))
            result.AddError(nameof(student.Email), "Enter a valid email address.");
        if (!Validators.IsNonNegative(student.MonthlyFee))
            result.AddError(nameof(student.MonthlyFee), "Monthly fee cannot be negative.");

        var dup = await _db.Students.IgnoreQueryFilters()
            .AnyAsync(s => s.AdmissionNumber == student.AdmissionNumber &&
                           (isNew || s.StudentId != student.StudentId), ct);
        if (dup)
            result.AddError(nameof(student.AdmissionNumber), "This admission number already exists.");

        return result;
    }

    public async Task<int> CreateAsync(Student student, CancellationToken ct = default)
    {
        student.CreatedDate = DateTime.UtcNow;
        student.CreatedBy = _session.CurrentUsername;
        student.IsActive = true;
        _db.Students.Add(student);
        await _db.SaveChangesAsync(ct);
        return student.StudentId;
    }

    public async Task UpdateAsync(Student student, CancellationToken ct = default)
    {
        student.ModifiedDate = DateTime.UtcNow;
        student.ModifiedBy = _session.CurrentUsername;
        _db.Students.Update(student);
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>Soft-delete: deactivates the student rather than removing the row.</summary>
    public async Task DeactivateAsync(int studentId, CancellationToken ct = default)
    {
        var student = await _db.Students.FirstOrDefaultAsync(s => s.StudentId == studentId, ct);
        if (student is null) return;
        student.IsActive = false;
        student.Status = StudentStatus.Left;
        student.ModifiedDate = DateTime.UtcNow;
        student.ModifiedBy = _session.CurrentUsername;
        await _db.SaveChangesAsync(ct);
    }

    public async Task<string> GetNextAdmissionNumberAsync(CancellationToken ct = default)
    {
        var year = DateTime.UtcNow.Year;
        var prefix = $"ADM-{year}-";
        var count = await _db.Students.IgnoreQueryFilters()
            .CountAsync(s => s.AdmissionNumber.StartsWith(prefix), ct);
        return $"{prefix}{(count + 1):D3}";
    }

    public async Task<IReadOnlyList<string>> GetClassNamesAsync(CancellationToken ct = default) =>
        await _db.Students.Select(s => s.ClassName).Distinct().OrderBy(c => c).ToListAsync(ct);
}
