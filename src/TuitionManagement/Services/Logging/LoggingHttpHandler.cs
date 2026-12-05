using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace TuitionManagement.Services.Logging;

/// <summary>
/// Logs every outbound API call (method, URL, status, elapsed) to <see cref="AppLog"/>.
/// Used by the remote/mobile data path so HTTP failures are visible in the Logs screen.
/// </summary>
public sealed class LoggingHttpHandler : DelegatingHandler
{
    public LoggingHttpHandler() : base(new HttpClientHandler()) { }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            sw.Stop();
            AppLog.Write(
                response.IsSuccessStatusCode ? LogLevel.Debug : LogLevel.Warning,
                "HTTP",
                $"{request.Method} {request.RequestUri} -> {(int)response.StatusCode} {response.StatusCode} in {sw.ElapsedMilliseconds}ms",
                null);
            return response;
        }
        catch (Exception ex)
        {
            sw.Stop();
            AppLog.Write(LogLevel.Error, "HTTP",
                $"{request.Method} {request.RequestUri} failed after {sw.ElapsedMilliseconds}ms", ex);
            throw;
        }
    }
}
