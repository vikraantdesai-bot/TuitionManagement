using System.Net;
using System.Text;
using System.Text.Json;
using TuitionManagement.Services.Logging;
using TuitionManagement.Services.Sms;

namespace TuitionManagement.Services.WhatsApp;

public interface IWhatsAppService
{
    /// <summary>False when no gateway is configured; sends are then logged instead of transmitted.</summary>
    bool IsConfigured { get; }
    Task<SmsResult> SendAsync(string mobile, string message, CancellationToken ct = default);
}

/// <summary>
/// Sends WhatsApp messages through a configurable gateway, mirroring <see cref="SmsService"/>.
/// A GatewayUrl containing "/api/messages" is the Veers Academy WhatsApp Send API (the FastAPI
/// Windows service) and is sent as POST/JSON {to, text} with an optional X-API-Key header. Any
/// other gateway URL is a GET template where {mobile}, {message}, {authkey} and {sender} are
/// substituted at send time, so it works with common providers (CallMeBot's free WhatsApp API,
/// MSG91, Twilio, WhatsApp Business Cloud API gateways). Settings are read live from
/// <see cref="ISettingsService"/>, so they can be changed at runtime (including on the APK)
/// without a rebuild. When no gateway is configured the message is written to the application
/// log instead of being transmitted.
/// </summary>
public class WhatsAppService : IWhatsAppService
{
    private readonly ISettingsService _settings;
    private static readonly HttpClient Http = new(new LoggingHttpHandler()) { Timeout = TimeSpan.FromSeconds(20) };

    public WhatsAppService(ISettingsService settings) => _settings = settings;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_settings.WhatsAppGatewayUrl) &&
        (IsWhatsAppApiGateway(_settings.WhatsAppGatewayUrl) || !string.IsNullOrWhiteSpace(_settings.WhatsAppAuthKey));

    public async Task<SmsResult> SendAsync(string mobile, string message, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(mobile))
            return SmsResult.Fail("No mobile number supplied.");

        var gatewayUrl = _settings.WhatsAppGatewayUrl;
        var authKey = _settings.WhatsAppAuthKey;
        var senderId = _settings.WhatsAppSenderId;

        // The Veers Academy WhatsApp Send API takes an optional auth key, so route it before the
        // log-only check, which template gateways (that always need an auth key) fall through to.
        if (IsWhatsAppApiGateway(gatewayUrl))
            return await SendViaWhatsAppApiAsync(gatewayUrl, authKey, mobile, message, ct);

        if (string.IsNullOrWhiteSpace(gatewayUrl) || string.IsNullOrWhiteSpace(authKey))
        {
            AppLog.Info(nameof(WhatsAppService), $"[WhatsApp not configured - logged only] To {mobile}: {message}");
            return SmsResult.Ok("WhatsApp logged only. Set the gateway URL and auth key in Settings to transmit.");
        }

        try
        {
            var url = gatewayUrl
                .Replace("{mobile}", WebUtility.UrlEncode(mobile), StringComparison.OrdinalIgnoreCase)
                .Replace("{message}", WebUtility.UrlEncode(message), StringComparison.OrdinalIgnoreCase)
                .Replace("{authkey}", WebUtility.UrlEncode(authKey), StringComparison.OrdinalIgnoreCase)
                .Replace("{sender}", WebUtility.UrlEncode(senderId ?? string.Empty), StringComparison.OrdinalIgnoreCase);

            var response = await Http.GetAsync(url, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                AppLog.Error(nameof(WhatsAppService), $"WhatsApp gateway returned {(int)response.StatusCode} for {mobile}: {body}");
                return SmsResult.Fail($"WhatsApp gateway error {(int)response.StatusCode}.");
            }

            AppLog.Info(nameof(WhatsAppService), $"WhatsApp sent to {mobile}: {message}");
            return SmsResult.Ok("WhatsApp sent.");
        }
        catch (Exception ex)
        {
            AppLog.Error(nameof(WhatsAppService), $"Failed to send WhatsApp to {mobile}: {ex.Message}", ex);
            return SmsResult.Fail("Could not reach the WhatsApp gateway. " + ex.Message);
        }
    }

    private static bool IsWhatsAppApiGateway(string? gatewayUrl) =>
        gatewayUrl?.Contains("/api/messages", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>
    /// Sends via the Veers Academy WhatsApp Send API (the FastAPI WhatsAppSendAPI Windows
    /// service): POST {gatewayUrl} (e.g. http://127.0.0.1:8000/api/messages) with a JSON body of
    /// { to, text } and an X-API-Key header when an auth key is configured. The service itself
    /// wraps the official Meta WhatsApp Cloud API.
    /// </summary>
    private async Task<SmsResult> SendViaWhatsAppApiAsync(string gatewayUrl, string authKey, string mobile, string message, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, gatewayUrl);
            if (!string.IsNullOrWhiteSpace(authKey))
                request.Headers.TryAddWithoutValidation("X-API-Key", authKey);
            request.Content = new StringContent(
                JsonSerializer.Serialize(new { to = mobile, text = message }),
                Encoding.UTF8,
                "application/json");

            var response = await Http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                AppLog.Error(nameof(WhatsAppService), $"WhatsApp API returned {(int)response.StatusCode} for {mobile}: {body}");
                return SmsResult.Fail($"WhatsApp API error {(int)response.StatusCode}.");
            }

            AppLog.Info(nameof(WhatsAppService), $"WhatsApp sent via WhatsApp API to {mobile}: {message}");
            return SmsResult.Ok("WhatsApp sent via WhatsApp API.");
        }
        catch (Exception ex)
        {
            AppLog.Error(nameof(WhatsAppService), $"Failed to send WhatsApp via WhatsApp API to {mobile}: {ex.Message}", ex);
            return SmsResult.Fail("Could not reach the WhatsApp API. " + ex.Message);
        }
    }
}
