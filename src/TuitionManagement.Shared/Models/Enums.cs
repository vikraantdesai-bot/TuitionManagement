namespace TuitionManagement.Models;

public enum Gender
{
    Male,
    Female,
    Other
}

public enum StudentStatus
{
    Active,
    Inactive,
    Completed,
    Left
}

public enum PaymentMode
{
    Cash,
    UPI,
    BankTransfer,
    Cheque,
    Other
}

public enum PaymentStatus
{
    Pending,
    PartiallyPaid,
    Paid
}

public enum TopicStatus
{
    NotStarted,
    InProgress,
    Completed,
    Revision
}

public enum AttendanceStatus
{
    Present,
    Absent,
    Late,
    Leave
}

public enum UserRole
{
    Admin,
    Teacher,
    Accountant
}

public enum SubjectBoard
{
    CBSE,
    SSC,
    ICSE,
    Other
}
