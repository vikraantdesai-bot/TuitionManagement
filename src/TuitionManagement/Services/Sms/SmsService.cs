using System.Net;
using System.Text;
using System.Text.Json;
using TuitionManagement.Services.Logging;

namespace TuitionManagement.Services.Sms;

public record SmsResult(bool Success, string Detail)
{
    public static SmsResult Ok(string detail) => new(true, detail);
    public static SmsResult Fail(string detail) => new(false, detail);
}

public interface ISmsService
{
    /// <summary>False when no gateway is configured; sends are then logged instead of transmitted.</summary>
    bool IsConfigured { get; }
    Task<SmsResult> SendAsync(string mobile, string message, CancellationToken ct = default);
}

/// <summary>
/// Sends SMS through a configurable HTTP gateway. The gateway URL is a template where
/// {mobile}, {message}, {authkey} and {sender} are substituted at send time, so it works with
/// common providers (MSG91, Fast2SMS, bulk-SMS portals). Gateway settings are read live from
/// <see cref="ISettingsService"/>, so they can be changed at runtime (including on the APK, where
/// appsettings.json is baked in) without a rebuild. When no gateway/auth key is configured the
/// message is written to the application log instead of being transmitted.
/// </summary>
public class SmsService : ISmsService
{
    private readonly ISettingsService _settings;
    private static readonly HttpClient Http = new(new LoggingHttpHandler()) { Timeout = TimeSpan.FromSeconds(20) };

    public SmsService(ISettingsService settings) => _settings = settings;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_settings.SmsGatewayUrl) && !string.IsNullOrWhiteSpace(_settings.SmsAuthKey);

    public async Task<SmsResult> SendAsync(string mobile, string message, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(mobile))
            return SmsResult.Fail("No mobile number supplied.");

        // On Android, send real SMS from the device's SIM first (no gateway/internet needed).
        // Falls through to the HTTP gateway (then log-only) when there is no SIM/telephony.
        if (NativeSms.IsSupported)
        {
            var native = await NativeSms.SendAsync(mobile, message);
            if (native.Success)
            {
                AppLog.Info(nameof(SmsService), $"SMS sent via SIM to {mobile}: {message}");
                return native;
            }
            AppLog.Info(nameof(SmsService), $"Native SIM SMS unavailable ({native.Detail}); trying gateway.");
        }

        var gatewayUrl = _settings.SmsGatewayUrl;
        var authKey = _settings.SmsAuthKey;
        var senderId = _settings.SmsSenderId;

        if (string.IsNullOrWhiteSpace(gatewayUrl) || string.IsNullOrWhiteSpace(authKey))
        {
            AppLog.Info(nameof(SmsService), $"[SMS not configured - logged only] To {mobile}: {message}");
            return SmsResult.Ok("SMS logged only. Set the gateway URL and auth key in Settings to transmit.");
        }

        try
        {
            // TextBee (textbee.dev) is a POST/JSON gateway with header auth, not a GET template.
            if (gatewayUrl.Contains("textbee.dev", StringComparison.OrdinalIgnoreCase))
                return await SendViaTextBeeAsync(gatewayUrl, authKey, mobile, message, ct);

            var url = gatewayUrl
                .Replace("{mobile}", WebUtility.UrlEncode(mobile), StringComparison.OrdinalIgnoreCase)
                .Replace("{message}", WebUtility.UrlEncode(message), StringComparison.OrdinalIgnoreCase)
                .Replace("{authkey}", WebUtility.UrlEncode(authKey), StringComparison.OrdinalIgnoreCase)
                .Replace("{sender}", WebUtility.UrlEncode(senderId ?? string.Empty), StringComparison.OrdinalIgnoreCase);

            var response = await Http.GetAsync(url, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                AppLog.Error(nameof(SmsService), $"SMS gateway returned {(int)response.StatusCode} for {mobile}: {body}");
                return SmsResult.Fail($"SMS gateway error {(int)response.StatusCode}.");
            }

            AppLog.Info(nameof(SmsService), $"SMS sent to {mobile}: {message}");
            return SmsResult.Ok("SMS sent.");
        }
        catch (Exception ex)
        {
            AppLog.Error(nameof(SmsService), $"Failed to send SMS to {mobile}: {ex.Message}", ex);
            return SmsResult.Fail("Could not reach the SMS gateway. " + ex.Message);
        }
    }

    /// <summary>
    /// Sends via the TextBee gateway: POST {gatewayUrl} with an x-api-key header and a JSON body
    /// of { recipients, message }. TextBee routes the SMS out through an Android phone running the
    /// TextBee app, so the desktop/Windows build can send real SMS without a SIM of its own.
    /// </summary>
    private async Task<SmsResult> SendViaTextBeeAsync(string gatewayUrl, string authKey, string mobile, string message, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, gatewayUrl);
            request.Headers.TryAddWithoutValidation("x-api-key", authKey);
            request.Content = new StringContent(
                JsonSerializer.Serialize(new { recipients = new[] { mobile }, message }),
                Encoding.UTF8,
                "application/json");

            var response = await Http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                AppLog.Error(nameof(SmsService), $"TextBee gateway returned {(int)response.StatusCode} for {mobile}: {body}");
                return SmsResult.Fail($"TextBee gateway error {(int)response.StatusCode}.");
            }

            AppLog.Info(nameof(SmsService), $"SMS sent via TextBee to {mobile}: {message}");
            return SmsResult.Ok("SMS sent via TextBee.");
        }
        catch (Exception ex)
        {
            AppLog.Error(nameof(SmsService), $"Failed to send SMS via TextBee to {mobile}: {ex.Message}", ex);
            return SmsResult.Fail("Could not reach the TextBee gateway. " + ex.Message);
        }
    }
}

