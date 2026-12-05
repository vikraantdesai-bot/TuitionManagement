namespace TuitionManagement.Models;

/// <summary>
/// One student's attendance for one calendar day. Recording attendance never changes
/// fee generation — it is a register, not a billing input.
/// </summary>
public class Attendance
{
    public int AttendanceId { get; set; }
    public int StudentId { get; set; }

    /// <summary>Calendar day with the time component always cleared.</summary>
    public DateTime AttendanceDate { get; set; }

    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;

    /// <summary>Free text, used for the reason behind a Leave.</summary>
    public string? Note { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? ModifiedDate { get; set; }
    public string? MarkedBy { get; set; }

    public Student? Student { get; set; }
}

/// <summary>
/// Single-letter marks for the monthly register sheet. Leave uses "V" because "L" is taken
/// by Late.
/// </summary>
public static class AttendanceMark
{
    public const string Present = "P";
    public const string Absent = "A";
    public const string Late = "L";
    public const string Leave = "V";

    public static string Of(AttendanceStatus status) => status switch
    {
        AttendanceStatus.Present => Present,
        AttendanceStatus.Absent => Absent,
        AttendanceStatus.Late => Late,
        AttendanceStatus.Leave => Leave,
        _ => string.Empty,
    };

    public static string Of(AttendanceStatus? status) => status.HasValue ? Of(status.Value) : string.Empty;
}
