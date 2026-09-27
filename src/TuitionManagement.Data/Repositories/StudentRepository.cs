using Microsoft.EntityFrameworkCore;
using TuitionManagement.Data;
using TuitionManagement.Models;

namespace TuitionManagement.Repositories;

public interface IStudentRepository : IRepository<Student>
{
    Task<IReadOnlyList<Student>> SearchAsync(string? term, StudentStatus? status, string? className, bool includeInactive, CancellationToken ct = default);
    Task<Student?> GetWithDetailsAsync(int studentId, CancellationToken ct = default);
    Task<bool> AdmissionNumberExistsAsync(string admissionNumber, int? excludeStudentId, CancellationToken ct = default);
    Task<string> NextAdmissionNumberAsync(int year, CancellationToken ct = default);
}

public class StudentRepository : Repository<Student>, IStudentRepository
{
    public StudentRepository(AppDbContext db) : base(db) { }

    public async Task<IReadOnlyList<Student>> SearchAsync(string? term, StudentStatus? status, string? className, bool includeInactive, CancellationToken ct = default)
    {
        var q = Set.AsNoTracking();

        if (!includeInactive)
            q = q.Where(s => s.IsActive);

        if (!string.IsNullOrWhiteSpace(term))
        {
            term = term.Trim();
            q = q.Where(s =>
                EF.Functions.Like(s.FullName, $"%{term}%") ||
                EF.Functions.Like(s.AdmissionNumber, $"%{term}%") ||
                EF.Functions.Like(s.MobileNumber, $"%{term}%") ||
                EF.Functions.Like(s.ClassName, $"%{term}%"));
        }

        if (status.HasValue)
            q = q.Where(s => s.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(className))
            q = q.Where(s => s.ClassName == className);

        return await q.OrderBy(s => s.FullName).ToListAsync(ct);
    }

    public Task<Student?> GetWithDetailsAsync(int studentId, CancellationToken ct = default) =>
        Set.AsNoTracking()
           .Include(s => s.StudentSubjects).ThenInclude(ss => ss.Subject)
           .Include(s => s.StudentFees)
           .FirstOrDefaultAsync(s => s.StudentId == studentId, ct);

    public async Task<bool> AdmissionNumberExistsAsync(string admissionNumber, int? excludeStudentId, CancellationToken ct = default)
    {
        var q = Set.IgnoreQueryFilters().Where(s => s.AdmissionNumber == admissionNumber);
        if (excludeStudentId.HasValue)
            q = q.Where(s => s.StudentId != excludeStudentId.Value);
        return await q.AnyAsync(ct);
    }

    public async Task<string> NextAdmissionNumberAsync(int year, CancellationToken ct = default)
    {
        var prefix = $"ADM-{year}-";
        var count = await Set.IgnoreQueryFilters()
            .CountAsync(s => s.AdmissionNumber.StartsWith(prefix), ct);
        return $"{prefix}{(count + 1):D3}";
    }
}
