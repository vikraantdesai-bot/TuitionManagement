using TuitionManagement.Helpers;
using TuitionManagement.Models;

namespace TuitionManagement.Services.Api;

/// <summary>IAuthService over the HTTP API. Used by the mobile targets.</summary>
public sealed class HttpAuthService : IAuthService
{
    private readonly ApiClient _api;
    private readonly ISessionService _session;

    public HttpAuthService(ApiClient api, ISessionService session)
    {
        _api = api;
        _session = session;
    }

    public async Task<AuthResult> AuthenticateAsync(string username, string password, CancellationToken ct = default)
    {
        try
        {
            var response = await _api.PostAsync<LoginResponse>("api/auth/login",
                new { Username = username, Password = password }, ct);

            _api.SetToken(response.Token);
            _session.SignIn(response.User);
            return AuthResult.Ok(response.User);
        }
        catch (ApiException ex)
        {
            return AuthResult.Fail(ex.Message);
        }
    }

    public async Task<(bool Success, string? Error)> ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken ct = default)
    {
        try
        {
            await _api.PostAsync("api/auth/change-password",
                new { CurrentPassword = currentPassword, NewPassword = newPassword }, ct);
            return (true, null);
        }
        catch (ApiException ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<(bool Success, string Detail)> TestConnectionAsync(CancellationToken ct = default)
    {
        try
        {
            var health = await _api.GetAsync<HealthResponse>("api/health", ct);
            return (health.Success, health.Detail);
        }
        catch (ApiException ex)
        {
            return (false, ex.Message);
        }
    }
}
