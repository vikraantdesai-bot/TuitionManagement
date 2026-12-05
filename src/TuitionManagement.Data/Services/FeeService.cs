using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TuitionManagement.Data;
using TuitionManagement.Helpers;
using TuitionManagement.Models;

namespace TuitionManagement.Services;

public class FeeService : IFeeService
{
    private readonly AppDbContext _db;
    private readonly ISessionService _session;
    private readonly ILogger<FeeService> _logger;

    public FeeService(AppDbContext db, ISessionService session, ILogger<FeeService> logger)
    {
        _db = db;
        _session = session;
        _logger = logger;
    }

    public async Task<FeeRow?> GetOrCreateMonthlyFeeAsync(int studentId, int month, int year, CancellationToken ct = default)
    {
        var fee = await _db.StudentFees.FirstOrDefaultAsync(f => f.StudentId == studentId && f.FeeMonth == month && f.FeeYear == year, ct);
        if (fee is null)
        {
            var student = await _db.Students.FirstOrDefaultAsync(s => s.StudentId == studentId, ct);
            if (student is null) return null;

            fee = new StudentFee
            {
                StudentId = studentId,
                FeeMonth = month,
                FeeYear = year,
                ExpectedFee = await GetExpectedMonthlyFeeAsync(student, ct),
                PaidAmount = 0,
                PaymentStatus = PaymentStatus.Pending,
                CreatedDate = DateTime.UtcNow
            };
            _db.StudentFees.Add(fee);
            await _db.SaveChangesAsync(ct);
        }
        var st = await GetStudentAsync(fee.StudentId, ct);
        return ToRow(fee, st?.FullName ?? string.Empty, st?.AdmissionNumber ?? string.Empty, st?.ClassName ?? string.Empty, st?.MobileNumber ?? string.Empty);
    }

    public async Task<int> GenerateMonthlyFeesForAllAsync(int month, int year, CancellationToken ct = default)
    {
        var students = await _db.Students.Where(s => s.IsActive && s.Status == StudentStatus.Active).ToListAsync(ct);
        var existing = await _db.StudentFees
            .Where(f => f.FeeMonth == month && f.FeeYear == year)
            .Select(f => f.StudentId)
            .ToListAsync(ct);
        var subjectTotals = await GetSubjectFeeTotalsAsync(ct);

        var created = 0;
        foreach (var s in students.Where(s => !existing.Contains(s.StudentId)))
        {
            var subjectTotal = subjectTotals.TryGetValue(s.StudentId, out var total) ? total : 0m;
            _db.StudentFees.Add(new StudentFee
            {
                StudentId = s.StudentId,
                FeeMonth = month,
                FeeYear = year,
                ExpectedFee = FeeRules.EffectiveMonthlyFee(subjectTotal, s.MonthlyFee),
                PaidAmount = 0,
                PaymentStatus = PaymentStatus.Pending,
                CreatedDate = DateTime.UtcNow
            });
            created++;
        }
        if (created > 0) await _db.SaveChangesAsync(ct);
        return created;
    }

    public async Task<IReadOnlyList<FeeRow>> GetFeeGridAsync(int month, int year, string? term, string? className, CancellationToken ct = default)
    {
        var students = _db.Students.AsNoTracking().Where(s => s.IsActive);
        if (!string.IsNullOrWhiteSpace(className)) students = students.Where(s => s.ClassName == className);
        if (!string.IsNullOrWhiteSpace(term))
        {
            var t = term.Trim();
            students = students.Where(s => EF.Functions.Like(s.FullName, $"%{t}%") || EF.Functions.Like(s.AdmissionNumber, $"%{t}%"));
        }

        var fees = _db.StudentFees.AsNoTracking().Where(f => f.FeeMonth == month && f.FeeYear == year);

        var joined =
            from s in students
            join f in fees on s.StudentId equals f.StudentId into fj
            from f in fj.DefaultIfEmpty()
            orderby s.FullName
            select new FeeRow
            {
                StudentFeeId = f != null ? f.StudentFeeId : 0,
                StudentId = s.StudentId,
                StudentName = s.FullName,
                AdmissionNumber = s.AdmissionNumber,
                ClassName = s.ClassName,
                MobileNumber = s.MobileNumber,
                FeeMonth = month,
                FeeYear = year,
                ExpectedFee = f != null ? f.ExpectedFee : s.MonthlyFee,
                PaidAmount = f != null ? f.PaidAmount : 0,
                Balance = (f != null ? f.ExpectedFee : s.MonthlyFee) - (f != null ? f.PaidAmount : 0),
                PaymentStatus = f != null ? f.PaymentStatus : PaymentStatus.Pending
            };

        var rows = await joined.ToListAsync(ct);
        var subjectTotals = await GetSubjectFeeTotalsAsync(ct);
        foreach (var r in rows)
        {
            r.Period = MonthName(month) + " " + year;

            // No fee record yet: roll up the subject fees, falling back to the
            // student's MonthlyFee that the projection already placed in ExpectedFee.
            if (r.StudentFeeId == 0)
            {
                var subjectTotal = subjectTotals.TryGetValue(r.StudentId, out var total) ? total : 0m;
                r.ExpectedFee = FeeRules.EffectiveMonthlyFee(subjectTotal, r.ExpectedFee);
                r.Balance = r.ExpectedFee;
            }
        }
        return rows;
    }

    public async Task<IReadOnlyList<FeeRow>> GetStudentHistoryAsync(int studentId, CancellationToken ct = default)
    {
        var student = await _db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.StudentId == studentId, ct);
        var rows = await _db.StudentFees.AsNoTracking()
            .Where(f => f.StudentId == studentId)
            .OrderByDescending(f => f.FeeYear).ThenByDescending(f => f.FeeMonth)
            .Select(f => new FeeRow
            {
                StudentFeeId = f.StudentFeeId,
                StudentId = f.StudentId,
                FeeMonth = f.FeeMonth,
                FeeYear = f.FeeYear,
                ExpectedFee = f.ExpectedFee,
                PaidAmount = f.PaidAmount,
                Balance = f.ExpectedFee - f.PaidAmount,
                PaymentStatus = f.PaymentStatus
            })
            .ToListAsync(ct);

        foreach (var r in rows)
        {
            r.StudentName = student?.FullName ?? string.Empty;
            r.AdmissionNumber = student?.AdmissionNumber ?? string.Empty;
            r.ClassName = student?.ClassName ?? string.Empty;
            r.MobileNumber = student?.MobileNumber ?? string.Empty;
            r.Period = MonthName(r.FeeMonth) + " " + r.FeeYear;
        }
        return rows;
    }

    public async Task<IReadOnlyList<PendingFeeRow>> GetPendingAsync(string? term, CancellationToken ct = default)
    {
        var today = DateTime.UtcNow.Date;
        var q =
            from f in _db.StudentFees.AsNoTracking()
            join s in _db.Students.AsNoTracking() on f.StudentId equals s.StudentId
            join r in _db.SmsReminders.AsNoTracking()
                    on new { f.StudentId, f.FeeYear, f.FeeMonth } equals new { r.StudentId, r.FeeYear, r.FeeMonth } into rj
            from r in rj.DefaultIfEmpty()
            where s.IsActive && (f.ExpectedFee - f.PaidAmount) > 0
            select new PendingFeeRow
            {
                StudentId = s.StudentId,
                StudentName = s.FullName,
                AdmissionNumber = s.AdmissionNumber,
                ClassName = s.ClassName,
                MobileNumber = s.MobileNumber,
                FeeMonth = f.FeeMonth,
                FeeYear = f.FeeYear,
                ExpectedFee = f.ExpectedFee,
                PaidAmount = f.PaidAmount,
                Outstanding = f.ExpectedFee - f.PaidAmount,
                ReminderStatus = r == null ? string.Empty : r.Status,
                ReminderChannel = r == null ? string.Empty : r.Channel,
                ReminderSentAt = r == null ? null : r.SentAtUtc
            };

        var rows = await q.ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(term))
        {
            var t = term.Trim();
            rows = rows.Where(r =>
                r.StudentName.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                r.AdmissionNumber.Contains(t, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        foreach (var r in rows)
        {
            r.Period = MonthName(r.FeeMonth) + " " + r.FeeYear;
            var dueDate = new DateTime(r.FeeYear, r.FeeMonth, 1);
            r.DaysPending = Math.Max(0, (today - dueDate).Days);
        }
        return rows.OrderByDescending(r => r.DaysPending).ThenBy(r => r.StudentName).ToList();
    }

    public async Task<IReadOnlyList<PaymentRow>> GetPaymentsAsync(int? studentId, PaymentMode? mode, DateTime? from, DateTime? to, CancellationToken ct = default)
    {
        var query = _db.FeePayments.AsNoTracking().AsQueryable();
        if (studentId.HasValue) query = query.Where(p => p.StudentId == studentId.Value);
        if (mode.HasValue) query = query.Where(p => p.PaymentMode == mode.Value);
        if (from.HasValue) query = query.Where(p => p.PaymentDate >= from.Value.Date);
        if (to.HasValue) query = query.Where(p => p.PaymentDate <= to.Value.Date);

        var payments = await query
            .Include(p => p.Student)
            .Include(p => p.StudentFee)
            .OrderByDescending(p => p.PaymentDate).ThenByDescending(p => p.PaymentId)
            .ToListAsync(ct);

        return payments.Select(p => new PaymentRow
        {
            PaymentId = p.PaymentId,
            ReceiptNumber = p.ReceiptNumber,
            StudentName = p.Student?.FullName ?? string.Empty,
            Amount = p.Amount,
            PaymentDate = p.PaymentDate,
            PaymentMode = p.PaymentMode,
            TransactionReference = p.TransactionReference,
            Remarks = p.Remarks,
            Period = p.StudentFee is null ? string.Empty : MonthName(p.StudentFee.FeeMonth) + " " + p.StudentFee.FeeYear
        }).ToList();
    }

    public async Task<PaymentResult> RecordPaymentAsync(PaymentInput input, CancellationToken ct = default)
    {
        if (input.Amount <= 0)
            return PaymentResult.Fail("Payment amount must be greater than zero.");
        if (input.StudentFeeId <= 0)
            return PaymentResult.Fail("Select a valid monthly fee record.");

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        try
        {
            var fee = await _db.StudentFees.FirstOrDefaultAsync(f => f.StudentFeeId == input.StudentFeeId, ct);
            if (fee is null)
                return PaymentResult.Fail("Fee record not found.");

            var balance = fee.ExpectedFee - fee.PaidAmount;
            if (!input.AllowAdvance && input.Amount > balance)
                return PaymentResult.Fail($"Payment exceeds outstanding balance of {balance:N2}. Enable advance payment to allow this.");

            var receipt = await GenerateReceiptNumberAsync(input.PaymentDate, ct);

            _db.FeePayments.Add(new FeePayment
            {
                StudentFeeId = fee.StudentFeeId,
                StudentId = fee.StudentId,
                Amount = input.Amount,
                PaymentDate = input.PaymentDate.Date,
                PaymentMode = input.PaymentMode,
                TransactionReference = input.TransactionReference,
                ReceiptNumber = receipt,
                Remarks = input.Remarks,
                EnteredBy = _session.CurrentUsername,
                CreatedDate = DateTime.UtcNow
            });

            fee.PaidAmount += input.Amount;
            fee.RecalculateStatus();
            fee.ModifiedDate = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation("Payment {Receipt} recorded for fee {FeeId}", receipt, fee.StudentFeeId);
            return PaymentResult.Ok(receipt);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to record payment for fee {FeeId}", input.StudentFeeId);
            await tx.RollbackAsync(ct);
            return PaymentResult.Fail("Payment could not be saved. " + ex.Message);
        }
    }

    public async Task<IReadOnlyList<PaymentRow>> GetPaymentsForFeeAsync(int studentFeeId, CancellationToken ct = default)
    {
        var payments = await _db.FeePayments.AsNoTracking()
            .Where(p => p.StudentFeeId == studentFeeId)
            .Include(p => p.Student)
            .Include(p => p.StudentFee)
            .OrderBy(p => p.PaymentDate).ThenBy(p => p.PaymentId)
            .ToListAsync(ct);

        return payments.Select(p => new PaymentRow
        {
            PaymentId = p.PaymentId,
            ReceiptNumber = p.ReceiptNumber,
            StudentName = p.Student?.FullName ?? string.Empty,
            Amount = p.Amount,
            PaymentDate = p.PaymentDate,
            PaymentMode = p.PaymentMode,
            TransactionReference = p.TransactionReference,
            Remarks = p.Remarks,
            Period = p.StudentFee is null ? string.Empty : MonthName(p.StudentFee.FeeMonth) + " " + p.StudentFee.FeeYear
        }).ToList();
    }

    public async Task<PaymentResult> UpdatePaymentAsync(PaymentEditInput input, CancellationToken ct = default)
    {
        if (input.Amount <= 0)
            return PaymentResult.Fail("Payment amount must be greater than zero.");
        if (input.PaymentId <= 0)
            return PaymentResult.Fail("Select a valid payment to edit.");

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        try
        {
            var payment = await _db.FeePayments.FirstOrDefaultAsync(p => p.PaymentId == input.PaymentId, ct);
            if (payment is null)
                return PaymentResult.Fail("Payment not found.");

            var fee = await _db.StudentFees.FirstOrDefaultAsync(f => f.StudentFeeId == payment.StudentFeeId, ct);
            if (fee is null)
                return PaymentResult.Fail("Fee record not found.");

            var delta = input.Amount - payment.Amount;
            var newPaid = fee.PaidAmount + delta;
            if (newPaid < 0)
                return PaymentResult.Fail("Edited amount would make the collected total negative.");

            var balanceAfter = fee.ExpectedFee - newPaid;
            if (!input.AllowAdvance && balanceAfter < 0)
                return PaymentResult.Fail($"Edited amount exceeds the expected fee by {-balanceAfter:N2}. Enable advance payment to allow this.");

            payment.Amount = input.Amount;
            payment.PaymentDate = input.PaymentDate.Date;
            payment.PaymentMode = input.PaymentMode;
            payment.TransactionReference = input.TransactionReference;
            payment.Remarks = input.Remarks;

            fee.PaidAmount = newPaid;
            fee.RecalculateStatus();
            fee.ModifiedDate = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation("Payment {Receipt} edited for fee {FeeId}", payment.ReceiptNumber, fee.StudentFeeId);
            return PaymentResult.Ok(payment.ReceiptNumber);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to edit payment {PaymentId}", input.PaymentId);
            await tx.RollbackAsync(ct);
            return PaymentResult.Fail("Payment could not be updated. " + ex.Message);
        }
    }

    public async Task<FeeReminderCheck> CheckFeeReminderAsync(int studentId, int month, int year, CancellationToken ct = default)
    {
        var student = await _db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.StudentId == studentId, ct);
        if (student is null)
            return new FeeReminderCheck(false, false, string.Empty, string.Empty, string.Empty, $"{MonthName(month)} {year}", 0m, string.Empty, null);

        var fee = await _db.StudentFees.AsNoTracking()
            .FirstOrDefaultAsync(f => f.StudentId == studentId && f.FeeMonth == month && f.FeeYear == year, ct);

        var existing = await _db.SmsReminders.AsNoTracking()
            .FirstOrDefaultAsync(r => r.StudentId == studentId && r.FeeMonth == month && r.FeeYear == year, ct);

        var outstanding = fee is null ? 0m : fee.ExpectedFee - fee.PaidAmount;
        return new FeeReminderCheck(
            FeeGenerated: fee is not null,
            HasDues: fee is not null && outstanding > 0,
            StudentName: student.FullName,
            GuardianName: string.IsNullOrWhiteSpace(student.GuardianName) ? student.FullName : student.GuardianName!,
            MobileNumber: student.MobileNumber,
            Period: $"{MonthName(month)} {year}",
            Outstanding: outstanding,
            ExistingStatus: existing?.Status ?? string.Empty,
            ExistingSentAtUtc: existing?.SentAtUtc);
    }

    public async Task RecordFeeReminderAsync(FeeReminderEntry entry, CancellationToken ct = default)
    {
        var reminder = await _db.SmsReminders
            .FirstOrDefaultAsync(r => r.StudentId == entry.StudentId && r.FeeMonth == entry.FeeMonth && r.FeeYear == entry.FeeYear, ct);

        if (reminder is null)
        {
            reminder = new SmsReminder
            {
                StudentId = entry.StudentId,
                FeeMonth = entry.FeeMonth,
                FeeYear = entry.FeeYear,
                CreatedUtc = DateTime.UtcNow
            };
            _db.SmsReminders.Add(reminder);
        }

        reminder.StudentFeeId = await _db.StudentFees.AsNoTracking()
            .Where(f => f.StudentId == entry.StudentId && f.FeeMonth == entry.FeeMonth && f.FeeYear == entry.FeeYear)
            .Select(f => (int?)f.StudentFeeId)
            .FirstOrDefaultAsync(ct);
        reminder.AmountDue = entry.AmountDue;
        reminder.MobileNumber = entry.MobileNumber;
        reminder.Message = entry.Message;
        reminder.Channel = entry.Channel;
        reminder.Status = entry.Status;
        reminder.ProviderMessageId = entry.ProviderMessageId;
        reminder.ErrorDetail = entry.ErrorDetail;
        reminder.SentAtUtc = entry.SentAtUtc;
        reminder.SentBy = _session.CurrentUsername;
        reminder.ModifiedUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation(
            "Fee reminder {Status} for student {StudentId} {Period} to {Mobile} via {Channel}: {Message}",
            reminder.Status, reminder.StudentId, $"{MonthName(reminder.FeeMonth)} {reminder.FeeYear}",
            reminder.MobileNumber, reminder.Channel, reminder.Message);
    }

    private async Task<string> GenerateReceiptNumberAsync(DateTime date, CancellationToken ct)
    {
        var dayStart = date.Date;
        var dayEnd = dayStart.AddDays(1);
        var todaysCount = await _db.FeePayments.CountAsync(p => p.PaymentDate >= dayStart && p.PaymentDate < dayEnd, ct);
        return $"RCP-{dayStart:yyyyMMdd}-{(todaysCount + 1):D6}";
    }

    private async Task<Student?> GetStudentAsync(int id, CancellationToken ct) =>
        await _db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.StudentId == id, ct);

    private async Task<decimal> GetExpectedMonthlyFeeAsync(Student student, CancellationToken ct)
    {
        var subjectFees = await _db.StudentSubjects.AsNoTracking()
            .Where(ss => ss.StudentId == student.StudentId && ss.IsActive)
            .Select(ss => ss.Fee ?? ss.Subject!.Fee)
            .ToListAsync(ct);

        return FeeRules.EffectiveMonthlyFee(subjectFees.Sum(), student.MonthlyFee);
    }

    /// <summary>Monthly fee total per student, from their active subject assignments.</summary>
    private async Task<Dictionary<int, decimal>> GetSubjectFeeTotalsAsync(CancellationToken ct)
    {
        var perStudent =
            from ss in _db.StudentSubjects.AsNoTracking()
            where ss.IsActive
            join sub in _db.Subjects.AsNoTracking() on ss.SubjectId equals sub.SubjectId
            group (ss.Fee ?? sub.Fee) by ss.StudentId into g
            select new { StudentId = g.Key, Total = g.Sum() };

        var totals = await perStudent.ToListAsync(ct);
        return totals.ToDictionary(x => x.StudentId, x => x.Total);
    }

    private static FeeRow ToRow(StudentFee f, string name, string adm, string cls, string mobile) => new()
    {
        StudentFeeId = f.StudentFeeId,
        StudentId = f.StudentId,
        StudentName = name,
        AdmissionNumber = adm,
        ClassName = cls,
        MobileNumber = mobile,
        FeeMonth = f.FeeMonth,
        FeeYear = f.FeeYear,
        Period = MonthName(f.FeeMonth) + " " + f.FeeYear,
        ExpectedFee = f.ExpectedFee,
        PaidAmount = f.PaidAmount,
        Balance = f.ExpectedFee - f.PaidAmount,
        PaymentStatus = f.PaymentStatus
    };

    private static string MonthName(int month) =>
        System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month);
}
