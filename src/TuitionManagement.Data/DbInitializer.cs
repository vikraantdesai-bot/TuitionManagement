using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TuitionManagement.Helpers;
using TuitionManagement.Models;

namespace TuitionManagement.Data;

/// <summary>
/// Prepares the database at startup. It is tolerant of all three provisioning paths:
///   1. You already ran Database/TuitionManagementDB.sql  -> schema exists, we only ensure an admin.
///   2. EF Core migrations exist                          -> we apply them.
///   3. Neither                                           -> we fall back to EnsureCreated from the model.
/// </summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(AppDbContext db, ILogger? logger = null)
    {
        if (!await TablesExistAsync(db))
        {
            var hasMigrations = db.Database.GetMigrations().Any();
            if (hasMigrations)
            {
                logger?.LogInformation("Applying EF Core migrations...");
                await db.Database.MigrateAsync();
            }
            else
            {
                logger?.LogInformation("No migrations found; creating schema with EnsureCreated...");
                await db.Database.EnsureCreatedAsync();
            }
        }

        await EnsureAdminAsync(db, logger);
    }

    private static async Task<bool> TablesExistAsync(AppDbContext db)
    {
        try
        {
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open)
                await conn.OpenAsync();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM sys.tables WHERE name = 'Users'";
            var result = await cmd.ExecuteScalarAsync();
            return result is not null && Convert.ToInt32(result) > 0;
        }
        catch
        {
            // Database likely does not exist yet.
            return false;
        }
    }

    private static async Task EnsureAdminAsync(AppDbContext db, ILogger? logger)
    {
        if (await db.Users.AnyAsync())
            return;

        db.Users.Add(new User
        {
            Username = "admin",
            PasswordHash = PasswordHasher.Hash("Admin@123"),
            FullName = "System Administrator",
            Role = UserRole.Admin,
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        logger?.LogInformation("Seeded default admin account (admin / Admin@123). Change this password.");
    }
}
