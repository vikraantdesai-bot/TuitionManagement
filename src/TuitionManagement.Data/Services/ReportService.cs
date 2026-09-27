using Microsoft.EntityFrameworkCore;
using TuitionManagement.Data;
using TuitionManagement.Models;

namespace TuitionManagement.Services;

public class ReportService : IReportService
{
    private readonly AppDbContext _db;
    public ReportService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<StudentReportRow>> GetStudentReportAsync(string? className, StudentStatus? status, CancellationToken ct = default)
    {
        var q = _db.Students.AsNoTracking().Where(s => s.IsActive);
        if (!string.IsNullOrWhiteSpace(className)) q = q.Where(s => s.ClassName == className);
        if (status.HasValue) q = q.Where(s => s.Status == status.Value);

        var students = await q.OrderBy(s => s.ClassName).ThenBy(s => s.FullName).ToListAsync(ct);
        var ids = students.Select(s => s.StudentId).ToList();

        var mappings = await _db.StudentSubjects.AsNoTracking()
            .Include(ss => ss.Subject)
            .Where(ss => ids.Contains(ss.StudentId) && ss.IsActive)
            .ToListAsync(ct);

        var lookup = mappings
            .GroupBy(ss => ss.StudentId)
            .ToDictionary(g => g.Key, g => string.Join(", ", g.Select(x => x.Subject?.SubjectName ?? string.Empty)));

        return students.Select(s => new StudentReportRow
        {
            StudentName = s.FullName,
            AdmissionNumber = s.AdmissionNumber,
            ClassName = s.ClassName,
            MobileNumber = s.MobileNumber,
            Status = s.Status,
            Subjects = lookup.TryGetValue(s.StudentId, out var sub) ? sub : string.Empty
        }).ToList();
    }

    public async Task<IReadOnlyList<FeeRow>> GetFeeReportAsync(int? month, int? year, PaymentStatus? status, CancellationToken ct = default)
    {
        var q = _db.StudentFees.AsNoTracking()
            .Include(f => f.Student)
            .AsQueryable();
        if (month.HasValue) q = q.Where(f => f.FeeMonth == month.Value);
        if (year.HasValue) q = q.Where(f => f.FeeYear == year.Value);
        if (status.HasValue) q = q.Where(f => f.PaymentStatus == status.Value);

        var fees = await q.OrderByDescending(f => f.FeeYear).ThenByDescending(f => f.FeeMonth).ToListAsync(ct);
        return fees.Select(f => new FeeRow
        {
            StudentFeeId = f.StudentFeeId,
            StudentId = f.StudentId,
            StudentName = f.Student?.FullName ?? string.Empty,
            AdmissionNumber = f.Student?.AdmissionNumber ?? string.Empty,
            ClassName = f.Student?.ClassName ?? string.Empty,
            FeeMonth = f.FeeMonth,
            FeeYear = f.FeeYear,
            Period = System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(f.FeeMonth) + " " + f.FeeYear,
            ExpectedFee = f.ExpectedFee,
            PaidAmount = f.PaidAmount,
            Balance = f.ExpectedFee - f.PaidAmount,
            PaymentStatus = f.PaymentStatus
        }).ToList();
    }

    public async Task<IReadOnlyList<OutstandingReportRow>> GetOutstandingReportAsync(CancellationToken ct = default)
    {
        var fees = await _db.StudentFees.AsNoTracking()
            .Include(f => f.Student)
            .Where(f => f.ExpectedFee - f.PaidAmount > 0 && f.Student!.IsActive)
            .ToListAsync(ct);

        return fees
            .GroupBy(f => f.StudentId)
            .Select(g =>
            {
                var s = g.First().Student!;
                return new OutstandingReportRow
                {
                    StudentName = s.FullName,
                    AdmissionNumber = s.AdmissionNumber,
                    MobileNumber = s.MobileNumber,
                    Outstanding = g.Sum(x => x.ExpectedFee - x.PaidAmount)
                };
            })
            .OrderByDescending(r => r.Outstanding)
            .ToList();
    }

    public async Task<IReadOnlyList<SyllabusProgressReportRow>> GetSyllabusProgressReportAsync(string? className, CancellationToken ct = default)
    {
        var students = _db.Students.AsNoTracking().Where(s => s.IsActive);
        if (!string.IsNullOrWhiteSpace(className)) students = students.Where(s => s.ClassName == className);
        var studentList = await students.ToListAsync(ct);

        var result = new List<SyllabusProgressReportRow>();
        foreach (var s in studentList)
        {
            var assigned = await _db.StudentSubjects.AsNoTracking()
                .Include(ss => ss.Subject)
                .Where(ss => ss.StudentId == s.StudentId && ss.IsActive)
                .ToListAsync(ct);

            foreach (var a in assigned)
            {
                var syllabusId = await _db.Syllabus
                    .Where(x => x.SubjectId == a.SubjectId && x.ClassName == s.ClassName && x.AcademicYear == s.AcademicYear)
                    .Select(x => (int?)x.SyllabusId).FirstOrDefaultAsync(ct);
                if (!syllabusId.HasValue) continue;

                var topicIds = await _db.SyllabusTopics
                    .Where(t => t.Chapter!.SyllabusId == syllabusId.Value).Select(t => t.TopicId).ToListAsync(ct);
                var statuses = await _db.StudentTopicProgress
                    .Where(p => p.StudentId == s.StudentId && topicIds.Contains(p.TopicId))
                    .ToDictionaryAsync(p => p.TopicId, p => p.Status, ct);

                int completed = 0, inProgress = 0, pending = 0;
                foreach (var id in topicIds)
                {
                    var st = statuses.TryGetValue(id, out var v) ? v : TopicStatus.NotStarted;
                    if (st == TopicStatus.Completed) completed++;
                    else if (st == TopicStatus.InProgress || st == TopicStatus.Revision) inProgress++;
                    else pending++;
                }

                result.Add(new SyllabusProgressReportRow
                {
                    StudentName = s.FullName,
                    SubjectName = a.Subject?.SubjectName ?? string.Empty,
                    ClassName = s.ClassName,
                    TotalTopics = topicIds.Count,
                    Completed = completed,
                    InProgress = inProgress,
                    Pending = pending,
                    ProgressPercent = topicIds.Count == 0 ? 0 : Math.Round(completed * 100.0 / topicIds.Count, 1)
                });
            }
        }
        return result;
    }
}
