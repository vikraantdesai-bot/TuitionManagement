using Microsoft.EntityFrameworkCore;
using TuitionManagement.Data;
using TuitionManagement.Models;

namespace TuitionManagement.Services;

/// <summary>
/// Daily attendance register. A row is keyed by (student, day) and updated in place, so
/// re-saving a day corrects it instead of duplicating it. Nothing here touches fees.
/// </summary>
public class AttendanceService : IAttendanceService
{
    private readonly AppDbContext _db;
    private readonly ISessionService _session;

    public AttendanceService(AppDbContext db, ISessionService session)
    {
        _db = db;
        _session = session;
    }

    /// <summary>
    /// Students the register offers to a given day: active, optionally one class. Named in
    /// alphabetical order so a parent or child can be found without knowing their class first.
    /// </summary>
    private IQueryable<Student> ScopedStudents(string? className, int? studentId)
    {
        var q = _db.Students.AsNoTracking().Where(s => s.IsActive && s.Status == StudentStatus.Active);
        if (!string.IsNullOrWhiteSpace(className)) q = q.Where(s => s.ClassName == className);
        if (studentId.HasValue) q = q.Where(s => s.StudentId == studentId.Value);
        return q.OrderBy(s => s.FullName).ThenBy(s => s.ClassName);
    }

    public async Task<IReadOnlyList<AttendanceRow>> GetDayAsync(DateTime date, string? className, CancellationToken ct = default)
    {
        var day = date.Date;

        var students = await ScopedStudents(className, null)
            .Select(s => new { s.StudentId, s.FullName, s.AdmissionNumber, s.ClassName })
            .ToListAsync(ct);

        var stored = await _db.StudentAttendance.AsNoTracking()
            .Where(a => a.AttendanceDate == day)
            .ToDictionaryAsync(a => a.StudentId, ct);

        return students.Select(s =>
        {
            stored.TryGetValue(s.StudentId, out var mark);
            return new AttendanceRow
            {
                AttendanceId = mark?.AttendanceId ?? 0,
                StudentId = s.StudentId,
                StudentName = s.FullName,
                AdmissionNumber = s.AdmissionNumber,
                ClassName = s.ClassName,
                AttendanceDate = day,
                Status = mark?.Status,
                Note = mark?.Note,
                MarkedBy = mark?.MarkedBy,
            };
        }).ToList();
    }

    public async Task<int> SaveDayAsync(DateTime date, IEnumerable<AttendanceEntry> entries, CancellationToken ct = default)
    {
        var day = date.Date;
        var list = entries.Where(e => e.StudentId > 0)
            .GroupBy(e => e.StudentId)
            .Select(g => g.Last())
            .ToList();
        if (list.Count == 0) return 0;

        // Only students that still exist can be marked; a row deleted while the screen was
        // open would otherwise raise a foreign-key error for the whole batch.
        var validIds = await _db.Students
            .Where(s => list.Select(e => e.StudentId).Contains(s.StudentId))
            .Select(s => s.StudentId)
            .ToListAsync(ct);

        var stored = await _db.StudentAttendance
            .Where(a => a.AttendanceDate == day && validIds.Contains(a.StudentId))
            .ToDictionaryAsync(a => a.StudentId, ct);

        var now = DateTime.UtcNow;
        var user = _session.CurrentUsername;

        foreach (var entry in list.Where(e => validIds.Contains(e.StudentId)))
        {
            var note = string.IsNullOrWhiteSpace(entry.Note) ? null : entry.Note.Trim();
            // A note is only meant to explain a leave; keeping it on a Present row would
            // leave a stale reason behind after the status is changed.
            if (entry.Status != AttendanceStatus.Leave) note = null;

            if (stored.TryGetValue(entry.StudentId, out var existing))
            {
                existing.Status = entry.Status;
                existing.Note = note;
                existing.ModifiedDate = now;
                existing.MarkedBy = user;
            }
            else
            {
                _db.StudentAttendance.Add(new Attendance
                {
                    StudentId = entry.StudentId,
                    AttendanceDate = day,
                    Status = entry.Status,
                    Note = note,
                    CreatedDate = now,
                    MarkedBy = user,
                });
            }
        }

        await _db.SaveChangesAsync(ct);
        return list.Count(e => validIds.Contains(e.StudentId));
    }

    public async Task<IReadOnlyList<AttendanceMonthRow>> GetMonthAsync(
        int year, int month, string? className, int? studentId, CancellationToken ct = default)
    {
        var first = new DateTime(year, month, 1);
        var last = first.AddMonths(1);
        var daysInMonth = DateTime.DaysInMonth(year, month);

        var students = await ScopedStudents(className, studentId)
            .Select(s => new { s.StudentId, s.FullName, s.AdmissionNumber, s.ClassName })
            .ToListAsync(ct);

        var marks = await _db.StudentAttendance.AsNoTracking()
            .Where(a => a.AttendanceDate >= first && a.AttendanceDate < last)
            .Select(a => new { a.StudentId, a.AttendanceDate, a.Status })
            .ToListAsync(ct);

        var byStudent = marks
            .GroupBy(a => a.StudentId)
            .ToDictionary(g => g.Key, g => g.ToList());

        return students.Select(s =>
        {
            var row = new AttendanceMonthRow
            {
                StudentId = s.StudentId,
                StudentName = s.FullName,
                AdmissionNumber = s.AdmissionNumber,
                ClassName = s.ClassName,
                DayMarks = Enumerable.Repeat(string.Empty, daysInMonth).ToList(),
            };

            if (byStudent.TryGetValue(s.StudentId, out var list))
            {
                foreach (var mark in list)
                {
                    var day = mark.AttendanceDate.Day;
                    if (day < 1 || day > daysInMonth) continue;
                    row.DayMarks[day - 1] = AttendanceMark.Of(mark.Status);
                    switch (mark.Status)
                    {
                        case AttendanceStatus.Present: row.Present++; break;
                        case AttendanceStatus.Absent: row.Absent++; break;
                        case AttendanceStatus.Late: row.Late++; break;
                        case AttendanceStatus.Leave: row.Leave++; break;
                    }
                }
            }
            return row;
        }).ToList();
    }

    public async Task<IReadOnlyList<AttendanceRow>> GetRecentAsync(int studentId, int take, CancellationToken ct = default)
    {
        var student = await _db.Students.AsNoTracking()
            .FirstOrDefaultAsync(s => s.StudentId == studentId, ct);
        if (student is null) return Array.Empty<AttendanceRow>();

        var rows = await _db.StudentAttendance.AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .OrderByDescending(a => a.AttendanceDate)
            .Take(Math.Max(1, take))
            .ToListAsync(ct);

        return rows.Select(a => new AttendanceRow
        {
            AttendanceId = a.AttendanceId,
            StudentId = a.StudentId,
            StudentName = student.FullName,
            AdmissionNumber = student.AdmissionNumber,
            ClassName = student.ClassName,
            AttendanceDate = a.AttendanceDate,
            Status = a.Status,
            Note = a.Note,
            MarkedBy = a.MarkedBy,
        }).ToList();
    }
}
