using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TuitionManagement.Models;
using TuitionManagement.Services;

namespace TuitionManagement.Api.Security;

public sealed record JwtOptions(string Key, string Issuer, string Audience, double ExpiryHours);

public static class JwtTokenFactory
{
    public const string FullNameClaim = "fullName";

    /// <summary>Minimum size for an HMAC-SHA256 signing key.</summary>
    public const int MinimumKeyLength = 32;

    /// <summary>
    /// Reads <c>Jwt</c> from configuration. A missing key is generated per process so the
    /// API can start without a secret in source; configure Jwt:Key to keep sessions valid
    /// across restarts.
    /// </summary>
    public static JwtOptions ReadOptions(IConfiguration configuration, ILogger logger)
    {
        var section = configuration.GetSection("Jwt");
        var key = section["Key"];

        if (string.IsNullOrWhiteSpace(key))
        {
            key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
            logger.LogWarning(
                "Jwt:Key is not configured. A random signing key was generated for this process, " +
                "so everyone must sign in again after the API restarts. Set Jwt__Key to make it stable.");
        }
        else if (key.Length < MinimumKeyLength)
        {
            throw new InvalidOperationException(
                $"Jwt:Key must be at least {MinimumKeyLength} characters long.");
        }

        return new JwtOptions(
            key,
            section["Issuer"] ?? "TuitionManagement.Api",
            section["Audience"] ?? "TuitionManagement",
            section.GetValue("ExpiryHours", 12d));
    }

    public static LoginResponse Create(User user, JwtOptions options)
    {
        var expires = DateTime.UtcNow.AddHours(options.ExpiryHours);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            Expires = expires,
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString(CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.Role, user.Role.ToString()),
                new Claim(FullNameClaim, user.FullName),
            }),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key)),
                SecurityAlgorithms.HmacSha256),
        };

        var token = new JsonWebTokenHandler().CreateToken(descriptor);

        // The hash never leaves the server, even though the client keeps this User in memory.
        var safeUser = new User
        {
            UserId = user.UserId,
            Username = user.Username,
            FullName = user.FullName,
            Role = user.Role,
            IsActive = user.IsActive,
            CreatedDate = user.CreatedDate,
            LastLoginDate = user.LastLoginDate,
        };

        return new LoginResponse(token, expires, safeUser);
    }
}
