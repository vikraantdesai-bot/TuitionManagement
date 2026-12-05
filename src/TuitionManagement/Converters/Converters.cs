using System.Globalization;
using Microsoft.Extensions.Logging;
using TuitionManagement.Models;

namespace TuitionManagement.Converters;

public class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool b ? !b : true;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool b ? !b : false;
}

public class StringNotEmptyToBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        !string.IsNullOrWhiteSpace(value as string);
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>True when the value is "present": a non-zero number, a non-empty string, or a non-null object.</summary>
public class HasValueToBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        null => false,
        int i => i > 0,
        long l => l > 0,
        string s => !string.IsNullOrWhiteSpace(s),
        _ => true
    };
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Formats a decimal as currency. Parameter is an optional culture name (default en-IN).</summary>
public class CurrencyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not decimal amount) return string.Empty;
        var ci = new CultureInfo(parameter as string ?? "en-IN");
        return amount.ToString("C2", ci);
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Status pills: ConverterParameter "soft" returns a light tint of the color for the chip background.</summary>
internal static class StatusTint
{
    public static Color Apply(Color color, object? parameter) =>
        parameter as string == "soft" ? color.WithAlpha(0.13f) : color;
}

/// <summary>Maps a PaymentStatus to a display color ("soft" parameter: light tint).</summary>
public class PaymentStatusToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => StatusTint.Apply(value switch
    {
        PaymentStatus.Paid => Color.FromArgb("#16A34A"),
        PaymentStatus.PartiallyPaid => Color.FromArgb("#D97706"),
        PaymentStatus.Pending => Color.FromArgb("#DC2626"),
        _ => Color.FromArgb("#64748B")
    }, parameter);
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Maps a StudentStatus to a display color ("soft" parameter: light tint).</summary>
public class StudentStatusToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => StatusTint.Apply(value switch
    {
        StudentStatus.Active => Color.FromArgb("#16A34A"),
        StudentStatus.Inactive => Color.FromArgb("#64748B"),
        StudentStatus.Completed => Color.FromArgb("#2563EB"),
        StudentStatus.Left => Color.FromArgb("#DC2626"),
        _ => Color.FromArgb("#64748B")
    }, parameter);
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Maps a TopicStatus to a symbol glyph + color via parameter ("color" or "icon").</summary>
public class TopicStatusConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var status = value is TopicStatus ts ? ts : TopicStatus.NotStarted;
        var mode = parameter as string ?? "color";
        if (mode == "icon")
            return status switch
            {
                TopicStatus.Completed => Icons.Checkmark,
                TopicStatus.InProgress => Icons.Play,
                TopicStatus.Revision => Icons.ArrowClockwise,
                _ => Icons.Circle
            };
        return status switch
        {
            TopicStatus.Completed => Color.FromArgb("#16A34A"),
            TopicStatus.InProgress => Color.FromArgb("#D97706"),
            TopicStatus.Revision => Color.FromArgb("#2563EB"),
            _ => Color.FromArgb("#94A3B8")
        };
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Maps an AttendanceStatus (or null for "not marked") to a display color.</summary>
public class AttendanceStatusToColorConverter : IValueConverter
{
    public static Color Of(AttendanceStatus? status) => status switch
    {
        AttendanceStatus.Present => Color.FromArgb("#15803D"),
        AttendanceStatus.Absent => Color.FromArgb("#DC2626"),
        AttendanceStatus.Late => Color.FromArgb("#EA580C"),
        AttendanceStatus.Leave => Color.FromArgb("#1D4ED8"),
        _ => Color.FromArgb("#5B6B84")
    };

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Of(value as AttendanceStatus?);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>
/// Opacity for one status chip: the bound status matches the chip's status (the converter
/// parameter) at full strength, every other chip fades back.
/// </summary>
public class AttendanceChipOpacityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value?.ToString() == parameter?.ToString() ? 1.0 : 0.3;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Converts a 0-100 percentage into a 0-1 value for ProgressBar.Progress.</summary>
public class PercentToProgressConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double d ? Math.Clamp(d / 100.0, 0, 1) : 0d;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>True when the bound enum's name equals the ConverterParameter string.</summary>
public class EnumEqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value?.ToString() == parameter?.ToString();
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>"Rahul Kumar Sharma" -> "RS": up to two initials for avatar badges.</summary>
public class InitialsConverter : IValueConverter
{
    public static string Of(string? name)
    {
        var parts = (name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => "?",
            1 => parts[0][..1].ToUpperInvariant(),
            _ => (parts[0][..1] + parts[^1][..1]).ToUpperInvariant()
        };
    }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => Of(value as string);
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Maps a log level to a badge color for the Logs screen.</summary>
public class LogLevelToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is LogLevel level ? level switch
        {
            LogLevel.Critical => Color.FromArgb("#7F1D1D"),
            LogLevel.Error => Color.FromArgb("#DC2626"),
            LogLevel.Warning => Color.FromArgb("#D97706"),
            LogLevel.Information => Color.FromArgb("#2563EB"),
            LogLevel.Debug => Color.FromArgb("#0EA5E9"),
            _ => Color.FromArgb("#64748B")
        } : Color.FromArgb("#64748B");

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
