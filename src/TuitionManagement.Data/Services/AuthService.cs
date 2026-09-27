using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TuitionManagement.Data;
using TuitionManagement.Helpers;
using TuitionManagement.Models;

namespace TuitionManagement.Services;

public class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly ISessionService _session;
    private readonly ILogger<AuthService> _logger;

    public AuthService(AppDbContext db, ISessionService session, ILogger<AuthService> logger)
    {
        _db = db;
        _session = session;
        _logger = logger;
    }

    public async Task<AuthResult> AuthenticateAsync(string username, string password, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return AuthResult.Fail("Username and password are required.");

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == username.Trim(), ct);
        if (user is null)
            return AuthResult.Fail("Invalid username or password.");

        if (!user.IsActive)
            return AuthResult.Fail("This account has been deactivated.");

        if (!PasswordHasher.Verify(password, user.PasswordHash))
        {
            _logger.LogWarning("Failed login attempt for username {Username}", username);
            return AuthResult.Fail("Invalid username or password.");
        }

        user.LastLoginDate = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        _session.SignIn(user);
        _logger.LogInformation("User {Username} signed in", user.Username);
        return AuthResult.Ok(user);
    }

    public async Task<(bool Success, string? Error)> ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken ct = default)
    {
        var user = _session.CurrentUser;
        if (user is null) return (false, "No user is signed in.");
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
            return (false, "New password must be at least 6 characters.");

        var dbUser = await _db.Users.FirstOrDefaultAsync(u => u.UserId == user.UserId, ct);
        if (dbUser is null) return (false, "User not found.");
        if (!PasswordHasher.Verify(currentPassword, dbUser.PasswordHash))
            return (false, "Current password is incorrect.");

        dbUser.PasswordHash = PasswordHasher.Hash(newPassword);
        await _db.SaveChangesAsync(ct);
        user.PasswordHash = dbUser.PasswordHash;
        _logger.LogInformation("Password changed for {Username}", dbUser.Username);
        return (true, null);
    }

    public async Task<(bool Success, string Detail)> TestConnectionAsync(CancellationToken ct = default)
    {
        try
        {
            var canConnect = await _db.Database.CanConnectAsync(ct);
            return canConnect
                ? (true, "Database connection successful.")
                : (false, "Could not reach the database. Check the connection string.");
        }
        catch (Exception ex)
        {
            return (false, "Connection error: " + ex.Message);
        }
    }
}
