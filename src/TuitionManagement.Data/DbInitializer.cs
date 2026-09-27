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

        await EnsureFeeColumnsAsync(db, logger);
        await EnsureAdminAsync(db, logger);
    }

    /// <summary>
    /// Adds columns introduced after the original schema. Both provisioning paths
    /// (script or EnsureCreated) leave an existing database untouched, so new
    /// columns are patched in additively here.
    /// </summary>
    private static async Task EnsureFeeColumnsAsync(AppDbContext db, ILogger? logger)
    {
        await AddColumnIfMissingAsync(db, "Subjects", "Fee",
            "DECIMAL(12,2) NOT NULL CONSTRAINT DF_Subjects_Fee DEFAULT (0)", logger);
        await AddColumnIfMissingAsync(db, "StudentSubjects", "Fee",
            "DECIMAL(12,2) NULL", logger);
    }

    private static async Task AddColumnIfMissingAsync(AppDbContext db, string table, string column, string definition, ILogger? logger)
    {
        try
        {
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open)
                await conn.OpenAsync();

            using (var check = conn.CreateCommand())
            {
                check.CommandText = $"SELECT COL_LENGTH('dbo.{table}', '{column}')";
                var length = await check.ExecuteScalarAsync();
                if (length is not null && length is not DBNull) return;
            }

            using var alter = conn.CreateCommand();
            alter.CommandText = $"ALTER TABLE dbo.{table} ADD {column} {definition}";
            await alter.ExecuteNonQueryAsync();
            logger?.LogInformation("Schema upgrade: added {Table}.{Column}.", table, column);
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Could not add column {Table}.{Column}; run Database/TuitionManagementDB.sql manually.", table, column);
            throw;
        }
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
