using Microsoft.EntityFrameworkCore;
using TuitionManagement.Api.Security;
using TuitionManagement.Data;
using TuitionManagement.Helpers;
using TuitionManagement.Services;

namespace TuitionManagement.Api.Endpoints;

public sealed record LoginRequest(string Username, string Password);
public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
        {
            try
            {
                var canConnect = await db.Database.CanConnectAsync(ct);
                return Results.Ok(new HealthResponse(canConnect, canConnect
                    ? "Database connection successful."
                    : "Could not reach the database. Check the connection string."));
            }
            catch (Exception ex)
            {
                return Results.Ok(new HealthResponse(false, "Connection error: " + ex.Message));
            }
        }).AllowAnonymous();

        api.MapPost("/auth/login", async (
            LoginRequest request, AppDbContext db, JwtOptions jwt, ILoggerFactory loggers, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
                return Results.BadRequest(new { detail = "Username and password are required." });

            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == request.Username.Trim(), ct);
            if (user is null || !PasswordHasher.Verify(request.Password, user.PasswordHash))
            {
                loggers.CreateLogger("Auth").LogWarning("Failed login attempt for username {Username}", request.Username);
                return Results.BadRequest(new { detail = "Invalid username or password." });
            }

            if (!user.IsActive)
                return Results.BadRequest(new { detail = "This account has been deactivated." });

            user.LastLoginDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            loggers.CreateLogger("Auth").LogInformation("User {Username} signed in", user.Username);

            return Results.Ok(JwtTokenFactory.Create(user, jwt));
        }).AllowAnonymous();

        api.MapPost("/auth/change-password", async (
            ChangePasswordRequest request, AppDbContext db, ISessionService session, ILoggerFactory loggers, CancellationToken ct) =>
        {
            var current = session.CurrentUser;
            if (current is null)
                return Results.Unauthorized();

            if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 6)
                return Results.BadRequest(new { detail = "New password must be at least 6 characters." });

            var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == current.UserId, ct);
            if (user is null)
                return Results.NotFound(new { detail = "User not found." });

            if (!PasswordHasher.Verify(request.CurrentPassword ?? string.Empty, user.PasswordHash))
                return Results.BadRequest(new { detail = "Current password is incorrect." });

            user.PasswordHash = PasswordHasher.Hash(request.NewPassword);
            await db.SaveChangesAsync(ct);
            loggers.CreateLogger("Auth").LogInformation("Password changed for {Username}", user.Username);

            return Results.NoContent();
        });
    }
}
