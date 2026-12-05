using Microsoft.Extensions.Configuration;

namespace TuitionManagement.Services;

public interface ISettingsService
{
    bool RememberUsername { get; set; }
    string RememberedUsername { get; set; }
    string DefaultAcademicYear { get; set; }

    /// <summary>Base address of the Tuition Management API used by the HTTP data services.</summary>
    string ApiBaseUrl { get; set; }

    /// <summary>SMS gateway URL template ({mobile}, {message}, {authkey}, {sender}). Empty = log-only.</summary>
    string SmsGatewayUrl { get; set; }
    /// <summary>SMS gateway auth/API key. Empty = log-only.</summary>
    string SmsAuthKey { get; set; }
    /// <summary>SMS sender/originator id substituted into the gateway URL template.</summary>
    string SmsSenderId { get; set; }

    /// <summary>
    /// Editable template for birthday-wish messages. Placeholders: {name}, {age}, {mobile}.
    /// </summary>
    string SmsBirthdayTemplate { get; set; }
    /// <summary>
    /// Editable template for fee-reminder messages. Placeholders: {name}, {amount}, {period}, {mobile}.
    /// </summary>
    string SmsFeeReminderTemplate { get; set; }

    /// <summary>WhatsApp gateway URL template ({mobile}, {message}, {authkey}, {sender}). Empty = log-only.</summary>
    string WhatsAppGatewayUrl { get; set; }
    /// <summary>WhatsApp gateway auth/API key. Empty = log-only.</summary>
    string WhatsAppAuthKey { get; set; }
    /// <summary>WhatsApp sender id substituted into the gateway URL template (optional).</summary>
    string WhatsAppSenderId { get; set; }
}

/// <summary>Persists small user preferences using MAUI's cross-platform Preferences store.</summary>
public class SettingsService : ISettingsService
{
    private const string RememberKey = "auth.remember";
    private const string RememberedUserKey = "auth.rememberedUser";
    private const string AcademicYearKey = "app.academicYear";
    private const string ApiBaseUrlKey = "api.baseUrl";
    private const string SmsGatewayUrlKey = "sms.gatewayUrl";
    private const string SmsAuthKeyKey = "sms.authKey";
    private const string SmsSenderIdKey = "sms.senderId";
    private const string SmsBirthdayTemplateKey = "sms.birthdayTemplate";
    private const string SmsFeeTemplateKey = "sms.feeTemplate";
    private const string WaGatewayUrlKey = "whatsapp.gatewayUrl";
    private const string WaAuthKeyKey = "whatsapp.authKey";
    private const string WaSenderIdKey = "whatsapp.senderId";

    private readonly string _defaultApiBaseUrl;
    private readonly string _defaultSmsGatewayUrl;
    private readonly string _defaultSmsAuthKey;
    private readonly string _defaultSmsSenderId;
    private readonly string _defaultWaGatewayUrl;
    private readonly string _defaultWaAuthKey;
    private readonly string _defaultWaSenderId;
    private readonly string _defaultBirthdayTemplate;
    private readonly string _defaultFeeTemplate;

    // Used when neither Preferences nor appsettings.json supplies a template.
    public const string FallbackBirthdayTemplate =
        "Happy Birthday {name}! Wishing you a very happy {age}th birthday and a wonderful year ahead. — Veers Academy";
    public const string FallbackFeeTemplate =
        "Dear parent, the fee of {amount} for {name} ({period}) is pending. Kindly pay at the earliest. — Veers Academy";

    public SettingsService(IConfiguration? configuration = null)
    {
        var configuredApi = configuration?["Api:BaseUrl"];
        _defaultApiBaseUrl = string.IsNullOrWhiteSpace(configuredApi)
            ? PlatformDefaultApiBaseUrl()
            : configuredApi.Trim().TrimEnd('/');

        _defaultSmsGatewayUrl = configuration?["Sms:GatewayUrl"]?.Trim() ?? string.Empty;
        _defaultSmsAuthKey = configuration?["Sms:AuthKey"]?.Trim() ?? string.Empty;
        _defaultSmsSenderId = configuration?["Sms:SenderId"]?.Trim() ?? string.Empty;

        _defaultWaGatewayUrl = configuration?["WhatsApp:GatewayUrl"]?.Trim() ?? string.Empty;
        _defaultWaAuthKey = configuration?["WhatsApp:AuthKey"]?.Trim() ?? string.Empty;
        _defaultWaSenderId = configuration?["WhatsApp:SenderId"]?.Trim() ?? string.Empty;

        var cfgBirthday = configuration?["Sms:BirthdayTemplate"]?.Trim();
        _defaultBirthdayTemplate = string.IsNullOrWhiteSpace(cfgBirthday) ? FallbackBirthdayTemplate : cfgBirthday;
        var cfgFee = configuration?["Sms:FeeReminderTemplate"]?.Trim();
        _defaultFeeTemplate = string.IsNullOrWhiteSpace(cfgFee) ? FallbackFeeTemplate : cfgFee;
    }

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
        set
        {
            var address = (value ?? string.Empty).Trim().TrimEnd('/');
            // A bare host:port (what people type on a phone keyboard) has no scheme, and
            // HttpClient rejects it, so default to plain HTTP.
            if (address.Length > 0 && !address.Contains("://")) address = "http://" + address;
            Preferences.Default.Set(ApiBaseUrlKey, address);
        }
    }

    public string SmsGatewayUrl
    {
        get => Preferences.Default.Get(SmsGatewayUrlKey, _defaultSmsGatewayUrl);
        set => Preferences.Default.Set(SmsGatewayUrlKey, value?.Trim() ?? string.Empty);
    }

    public string SmsAuthKey
    {
        get => Preferences.Default.Get(SmsAuthKeyKey, _defaultSmsAuthKey);
        set => Preferences.Default.Set(SmsAuthKeyKey, value?.Trim() ?? string.Empty);
    }

    public string SmsSenderId
    {
        get => Preferences.Default.Get(SmsSenderIdKey, _defaultSmsSenderId);
        set => Preferences.Default.Set(SmsSenderIdKey, value?.Trim() ?? string.Empty);
    }

    public string WhatsAppGatewayUrl
    {
        get => Preferences.Default.Get(WaGatewayUrlKey, _defaultWaGatewayUrl);
        set => Preferences.Default.Set(WaGatewayUrlKey, value?.Trim() ?? string.Empty);
    }

    public string WhatsAppAuthKey
    {
        get => Preferences.Default.Get(WaAuthKeyKey, _defaultWaAuthKey);
        set => Preferences.Default.Set(WaAuthKeyKey, value?.Trim() ?? string.Empty);
    }

    public string WhatsAppSenderId
    {
        get => Preferences.Default.Get(WaSenderIdKey, _defaultWaSenderId);
        set => Preferences.Default.Set(WaSenderIdKey, value?.Trim() ?? string.Empty);
    }

    public string SmsBirthdayTemplate
    {
        get => Preferences.Default.Get(SmsBirthdayTemplateKey, _defaultBirthdayTemplate);
        set => Preferences.Default.Set(SmsBirthdayTemplateKey,
            string.IsNullOrWhiteSpace(value) ? _defaultBirthdayTemplate : value.Trim());
    }

    public string SmsFeeReminderTemplate
    {
        get => Preferences.Default.Get(SmsFeeTemplateKey, _defaultFeeTemplate);
        set => Preferences.Default.Set(SmsFeeTemplateKey,
            string.IsNullOrWhiteSpace(value) ? _defaultFeeTemplate : value.Trim());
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
