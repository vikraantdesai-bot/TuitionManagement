namespace TuitionManagement.Helpers;

/// <summary>
/// A student's monthly bill rolls up from their enrolled subjects. When that
/// total is zero — no subjects assigned, or subject fees not configured yet —
/// the student's flat MonthlyFee is charged instead.
/// </summary>
public static class FeeRules
{
    public static decimal EffectiveMonthlyFee(decimal subjectTotal, decimal fallbackFee) =>
        subjectTotal > 0 ? subjectTotal : fallbackFee;
}
