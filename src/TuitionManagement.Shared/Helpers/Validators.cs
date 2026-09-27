using System.Text.RegularExpressions;

namespace TuitionManagement.Helpers;

/// <summary>Shared field validators used by ViewModels and Services.</summary>
public static partial class Validators
{
    public static bool IsValidEmail(string? email) =>
        !string.IsNullOrWhiteSpace(email) && EmailRegex().IsMatch(email);

    public static bool IsValidMobile(string? mobile) =>
        !string.IsNullOrWhiteSpace(mobile) && MobileRegex().IsMatch(mobile.Trim());

    public static bool IsRequired(string? value) => !string.IsNullOrWhiteSpace(value);

    public static bool IsPositive(decimal value) => value > 0;

    public static bool IsNonNegative(decimal value) => value >= 0;

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();

    // 10 digits, optionally with a leading + or country code and separators.
    [GeneratedRegex(@"^\+?[0-9][0-9\s\-()]{7,17}[0-9]$", RegexOptions.Compiled)]
    private static partial Regex MobileRegex();
}

/// <summary>Result of a validation pass. Empty <see cref="Errors"/> means valid.</summary>
public class ValidationResult
{
    public Dictionary<string, string> Errors { get; } = new();

    public bool IsValid => Errors.Count == 0;

    public void AddError(string field, string message) => Errors[field] = message;

    public string FirstError => Errors.Values.FirstOrDefault() ?? string.Empty;

    public string? this[string field] => Errors.TryGetValue(field, out var m) ? m : null;
}
