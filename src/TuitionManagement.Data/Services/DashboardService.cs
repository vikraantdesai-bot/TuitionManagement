using Microsoft.EntityFrameworkCore;
using TuitionManagement.Data;
using TuitionManagement.Models;

namespace TuitionManagement.Services;

public class DashboardService : IDashboardService
{
    private readonly AppDbContext _db;
    public DashboardService(AppDbContext db) => _db = db;

    public async Task<DashboardStats> GetStatsAsync(int newAdmissionWithinDays = 30, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var month = now.Month;
        var year = now.Year;
        var cutoff = now.Date.AddDays(-newAdmissionWithinDays);

        var students = await _db.Students.AsNoTracking().Where(s => s.IsActive).ToListAsync(ct);

        var currentFees = await _db.StudentFees.AsNoTracking()
            .Where(f => f.FeeMonth == month && f.FeeYear == year)
            .ToListAsync(ct);

        var totalOutstanding = await _db.StudentFees.AsNoTracking()
            .Where(f => f.ExpectedFee - f.PaidAmount > 0)
            .SumAsync(f => (decimal?)(f.ExpectedFee - f.PaidAmount), ct) ?? 0m;

        var progress = await _db.StudentTopicProgress.AsNoTracking().ToListAsync(ct);

        return new DashboardStats
        {
            TotalStudents = students.Count,
            ActiveStudents = students.Count(s => s.Status == StudentStatus.Active),
            InactiveStudents = students.Count(s => s.Status == StudentStatus.Inactive),
            NewAdmissions = students.Count(s => s.AdmissionDate >= cutoff),

            CurrentMonthExpected = currentFees.Sum(f => f.ExpectedFee),
            CurrentMonthPaid = currentFees.Sum(f => f.PaidAmount),
            CurrentMonthPending = currentFees.Sum(f => f.ExpectedFee) - currentFees.Sum(f => f.PaidAmount),
            TotalOutstanding = totalOutstanding,

            TotalSubjects = await _db.Subjects.CountAsync(s => s.IsActive, ct),
            CompletedTopics = progress.Count(p => p.Status == TopicStatus.Completed),
            TopicsInProgress = progress.Count(p => p.Status == TopicStatus.InProgress),
            TopicsPending = progress.Count(p => p.Status == TopicStatus.NotStarted)
        };
    }
}
