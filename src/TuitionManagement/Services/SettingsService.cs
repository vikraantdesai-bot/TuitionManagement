namespace TuitionManagement.Services;

public interface ISettingsService
{
    bool RememberUsername { get; set; }
    string RememberedUsername { get; set; }
    string DefaultAcademicYear { get; set; }

    /// <summary>Base address of the Tuition Management API used by the HTTP data services.</summary>
    string ApiBaseUrl { get; set; }
}

/// <summary>Persists small user preferences using MAUI's cross-platform Preferences store.</summary>
public class SettingsService : ISettingsService
{
    private const string RememberKey = "auth.remember";
    private const string RememberedUserKey = "auth.rememberedUser";
    private const string AcademicYearKey = "app.academicYear";
    private const string ApiBaseUrlKey = "api.baseUrl";

    private readonly string _defaultApiBaseUrl;

    public SettingsService(string? configuredApiBaseUrl = null) =>
        _defaultApiBaseUrl = string.IsNullOrWhiteSpace(configuredApiBaseUrl)
            ? PlatformDefaultApiBaseUrl()
            : configuredApiBaseUrl.Trim().TrimEnd('/');

    public bool RememberUsername
    {
        get => Preferences.Default.Get(RememberKey, false);
        set => Preferences.Default.Set(RememberKey, value);
    }

    public string RememberedUsername
    {
        get => Preferences.Default.Get(RememberedUserKey, string.Empty);
        set => Preferences.Default.Set(RememberedUserKey, value);
    }

    public string DefaultAcademicYear
    {
        get => Preferences.Default.Get(AcademicYearKey, "2026-27");
        set => Preferences.Default.Set(AcademicYearKey, value);
    }

    public string ApiBaseUrl
    {
        get => Preferences.Default.Get(ApiBaseUrlKey, _defaultApiBaseUrl);
        set => Preferences.Default.Set(ApiBaseUrlKey, value.Trim().TrimEnd('/'));
    }

    // The Android emulator reaches the host machine through 10.0.2.2; everywhere else
    // the API runs on the same machine as the app during development.
    private static string PlatformDefaultApiBaseUrl() =>
#if ANDROID
        "http://10.0.2.2:5180";
#else
        "http://localhost:5180";
#endif
}
