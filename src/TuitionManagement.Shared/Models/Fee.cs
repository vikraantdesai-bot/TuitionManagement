using System.ComponentModel.DataAnnotations.Schema;

namespace TuitionManagement.Models;

public class StudentFee
{
    public int StudentFeeId { get; set; }
    public int StudentId { get; set; }
    public int FeeMonth { get; set; }
    public int FeeYear { get; set; }
    public decimal ExpectedFee { get; set; }
    public decimal PaidAmount { get; set; }
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? ModifiedDate { get; set; }

    public Student? Student { get; set; }
    public ICollection<FeePayment> Payments { get; set; } = new List<FeePayment>();

    [NotMapped]
    public decimal Balance => ExpectedFee - PaidAmount;

    [NotMapped]
    public string MonthName => System.Globalization.CultureInfo.InvariantCulture
        .DateTimeFormat.GetMonthName(FeeMonth);

    [NotMapped]
    public string Period => $"{MonthName} {FeeYear}";

    /// <summary>Recomputes PaidAmount-derived status. Call after changing payments.</summary>
    public void RecalculateStatus()
    {
        PaymentStatus = PaidAmount <= 0
            ? PaymentStatus.Pending
            : PaidAmount >= ExpectedFee
                ? PaymentStatus.Paid
                : PaymentStatus.PartiallyPaid;
    }
}

public class FeePayment
{
    public int PaymentId { get; set; }
    public int StudentFeeId { get; set; }
    public int StudentId { get; set; }
    public decimal Amount { get; set; }
    public DateTime PaymentDate { get; set; } = DateTime.UtcNow.Date;
    public PaymentMode PaymentMode { get; set; } = PaymentMode.Cash;
    public string? TransactionReference { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public string? Remarks { get; set; }
    public string? EnteredBy { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public StudentFee? StudentFee { get; set; }
    public Student? Student { get; set; }
}
