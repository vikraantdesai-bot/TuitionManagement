using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TuitionManagement.Services.Api;

/// <summary>Thrown for any failed API call. Message is safe to show to the user.</summary>
public sealed class ApiException : Exception
{
    public int? StatusCode { get; }

    public ApiException(string message, int? statusCode = null) : base(message) => StatusCode = statusCode;
}

/// <summary>
/// Thin JSON client for the Tuition Management API. Handles the bearer token,
/// camelCase payloads and turns error responses into <see cref="ApiException"/>.
/// </summary>
public sealed class ApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReferenceHandler = ReferenceHandler.IgnoreCycles,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _http;
    private readonly Func<string> _baseUrl;
    private string? _token;

    public ApiClient(HttpClient http, Func<string> baseUrlProvider)
    {
        _http = http;
        _baseUrl = baseUrlProvider;
        _http.Timeout = TimeSpan.FromSeconds(30);
    }

    /// <summary>Resolved per call so the server address can be changed while the app runs.</summary>
    public string BaseUrl => _baseUrl().TrimEnd('/');

    public bool HasToken => !string.IsNullOrEmpty(_token);

    public void SetToken(string? token) => _token = token;

    public Task<T> GetAsync<T>(string path, CancellationToken ct = default) =>
        SendAsync<T>(HttpMethod.Get, path, null, ct);

    public Task<T?> GetOptionalAsync<T>(string path, CancellationToken ct = default) where T : class =>
        SendOptionalAsync<T>(HttpMethod.Get, path, null, ct);

    public Task PostAsync(string path, object? body = null, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, path, body, ct);

    public Task<T> PostAsync<T>(string path, object? body = null, CancellationToken ct = default) =>
        SendAsync<T>(HttpMethod.Post, path, body, ct);

    /// <summary>POSTs raw bytes (image uploads for OCR) and deserializes the JSON response.</summary>
    public async Task<T> PostBytesAsync<T>(string path, byte[] content, string contentType, CancellationToken ct = default)
    {
        using var httpContent = new ByteArrayContent(content);
        httpContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        using var response = await ExecuteAsync(HttpMethod.Post, path, httpContent, ct).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NoContent || response.Content.Headers.ContentLength == 0)
            throw new ApiException("The server returned an empty response.", (int)response.StatusCode);

        var result = await ReadAsync<T>(response, ct).ConfigureAwait(false);
        return result ?? throw new ApiException("The server returned an unexpected response.", (int)response.StatusCode);
    }

    public Task<T?> PostOptionalAsync<T>(string path, object? body = null, CancellationToken ct = default) where T : class =>
        SendOptionalAsync<T>(HttpMethod.Post, path, body, ct);

    public Task PutAsync(string path, object? body = null, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, path, body, ct);

    public Task<T> PutAsync<T>(string path, object? body = null, CancellationToken ct = default) =>
        SendAsync<T>(HttpMethod.Put, path, body, ct);

    public Task DeleteAsync(string path, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, path, null, ct);

    /// <summary>Builds an escaped query string. Null values are omitted.</summary>
    public static string Query(params (string Key, object? Value)[] parts)
    {
        var items = new List<string>();
        foreach (var (key, value) in parts)
        {
            if (value is null) continue;
            var text = value switch
            {
                bool b => b ? "true" : "false",
                DateTime d => d.ToString("O"),
                Enum e => e.ToString(),
                _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture),
            };
            if (string.IsNullOrEmpty(text)) continue;
            items.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(text)}");
        }
        return items.Count == 0 ? string.Empty : "?" + string.Join("&", items);
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var response = await ExecuteAsync(method, path, body, ct).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NoContent || response.Content.Headers.ContentLength == 0)
            throw new ApiException("The server returned an empty response.", (int)response.StatusCode);

        var result = await ReadAsync<T>(response, ct).ConfigureAwait(false);
        if (result is null)
            throw new ApiException("The server returned an unexpected response.", (int)response.StatusCode);
        return result;
    }

    private async Task<T?> SendOptionalAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct) where T : class
    {
        using var response = await ExecuteAsync(method, path, body, ct).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        if (response.StatusCode == HttpStatusCode.NoContent || response.Content.Headers.ContentLength == 0)
            return null;

        return await ReadAsync<T?>(response, ct).ConfigureAwait(false);
    }

    private async Task SendAsync(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var response = await ExecuteAsync(method, path, body, ct).ConfigureAwait(false);
        await ThrowIfErrorAsync(response, ct).ConfigureAwait(false);
    }

    private Task<HttpResponseMessage> ExecuteAsync(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        var content = body is null
            ? null
            : new StringContent(JsonSerializer.Serialize(body, JsonOptions), Encoding.UTF8, "application/json");
        return ExecuteAsync(method, path, content, ct);
    }

    private async Task<HttpResponseMessage> ExecuteAsync(HttpMethod method, string path, HttpContent? content, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, $"{BaseUrl}/{path.TrimStart('/')}")
        {
            Content = content,
        };
        if (HasToken)
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _token);

        try
        {
            return await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ApiException($"The server at {BaseUrl} did not respond in time.");
        }
        catch (HttpRequestException ex)
        {
            throw new ApiException($"Cannot reach the server at {BaseUrl}. Make sure the API is running and the address is correct. ({ex.Message})");
        }
    }

    private static async Task<T?> ReadAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        await ThrowIfErrorAsync(response, ct).ConfigureAwait(false);
        var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions, ct).ConfigureAwait(false);
    }

    private static async Task ThrowIfErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;

        string message;
        try
        {
            var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            message = ExtractError(body) ?? $"Request failed ({(int)response.StatusCode}).";
        }
        catch
        {
            message = $"Request failed ({(int)response.StatusCode}).";
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized)
            message = string.IsNullOrWhiteSpace(message) || message.StartsWith("Request failed")
                ? "Your session has expired. Please sign in again."
                : message;

        // An older server simply has no such route; without this the user sees a bare status code.
        if (response.StatusCode == HttpStatusCode.NotFound)
            message = string.IsNullOrWhiteSpace(message) || message.StartsWith("Request failed")
                ? "The connected server does not recognise this request. Update TuitionManagement.Api on the computer it runs on."
                : message;

        throw new ApiException(message, (int)response.StatusCode);
    }

    private static string? ExtractError(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;

            foreach (var name in new[] { "error", "detail", "message", "title" })
            {
                if (root.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String)
                {
                    var value = prop.GetString();
                    if (!string.IsNullOrWhiteSpace(value)) return value;
                }
            }
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
