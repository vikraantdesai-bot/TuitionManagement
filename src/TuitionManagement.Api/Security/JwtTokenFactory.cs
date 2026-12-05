using System.Globalization;
using System.Security.AccessControl;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Principal;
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

    /// <summary>File that holds the generated signing key when Jwt:Key is not configured.</summary>
    public const string KeyFileName = "jwt-signing.key";

    /// <summary>
    /// Reads <c>Jwt</c> from configuration. When Jwt:Key is blank, a random key is generated
    /// once and kept in <see cref="KeyFileName"/> under <paramref name="keyFolder"/>, so
    /// sessions survive service restarts and updates without a secret in source.
    /// </summary>
    public static JwtOptions ReadOptions(IConfiguration configuration, ILogger logger, string keyFolder)
    {
        var section = configuration.GetSection("Jwt");
        var key = section["Key"];

        if (string.IsNullOrWhiteSpace(key))
        {
            key = LoadOrCreateKey(Path.Combine(keyFolder, KeyFileName), logger);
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

    private static string LoadOrCreateKey(string path, ILogger logger)
    {
        try
        {
            if (File.Exists(path))
            {
                var existing = File.ReadAllText(path).Trim();
                if (existing.Length >= MinimumKeyLength) return existing;
            }

            var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
            WriteProtected(path, key);
            logger.LogInformation("Generated a JWT signing key and saved it to {Path}.", path);
            return key;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex,
                "Could not read or save {Path}. Using a per-process signing key, so everyone must " +
                "sign in again after the API restarts. Set Jwt__Key to make it stable.", path);
            return Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        }
    }

    /// <summary>Writes the key readable only by SYSTEM, Administrators and the current account.</summary>
    private static void WriteProtected(string path, string content)
    {
        var security = new FileSecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var sid in new[]
                 {
                     new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                     new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
                     WindowsIdentity.GetCurrent().User,
                 })
        {
            if (sid is null) continue;
            security.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl, AccessControlType.Allow));
        }

        if (File.Exists(path)) File.Delete(path);
        using var stream = new FileInfo(path).Create(
            FileMode.CreateNew, FileSystemRights.FullControl, FileShare.None, 4096, FileOptions.None, security);
        using var writer = new StreamWriter(stream);
        writer.Write(content);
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
