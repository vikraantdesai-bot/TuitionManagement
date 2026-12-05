using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TuitionManagement.Helpers;
using TuitionManagement.Models;

namespace TuitionManagement.Data;

/// <summary>
/// Prepares the database at startup. It is tolerant of all three provisioning paths:
///   1. You already ran Database/TuitionManagementDB.mysql.sql -> schema exists, we only ensure an admin.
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
        await EnsureSmsReminderTableAsync(db, logger);
        await EnsureAttendanceTableAsync(db, logger);
        await EnsureChapterProgressTableAsync(db, logger);
        await EnsureAdminAsync(db, logger);
    }

    /// <summary>
    /// Creates the daily attendance register when the database predates it. One row per
    /// student per day; marking attendance has no effect on fees.
    /// </summary>
    private static async Task EnsureAttendanceTableAsync(AppDbContext db, ILogger? logger)
    {
        try
        {
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open)
                await conn.OpenAsync();

            using var check = conn.CreateCommand();
            check.CommandText =
                "SELECT COUNT(*) FROM information_schema.tables " +
                "WHERE table_schema = DATABASE() AND LOWER(table_name) = 'studentattendance'";
            var result = await check.ExecuteScalarAsync();
            if (result is not null && Convert.ToInt32(result) > 0) return;

            using var create = conn.CreateCommand();
            create.CommandText = """
                CREATE TABLE StudentAttendance (
                    AttendanceId INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                    StudentId INT NOT NULL,
                    AttendanceDate DATE NOT NULL,
                    Status VARCHAR(20) NOT NULL DEFAULT 'Present',
                    Note VARCHAR(300) NULL,
                    CreatedDate DATETIME(6) NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
                    ModifiedDate DATETIME(6) NULL,
                    MarkedBy VARCHAR(50) NULL,
                    CONSTRAINT FK_StudentAttendance_Students FOREIGN KEY (StudentId) REFERENCES Students(StudentId) ON DELETE CASCADE,
                    UNIQUE INDEX IX_StudentAttendance_Student_Date (StudentId, AttendanceDate),
                    INDEX IX_StudentAttendance_Date (AttendanceDate)
                ) CHARACTER SET utf8mb4
                """;
            await create.ExecuteNonQueryAsync();
            logger?.LogInformation("Schema upgrade: created StudentAttendance table.");
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Could not create the StudentAttendance table; run Database/TuitionManagementDB.mysql.sql manually.");
            throw;
        }
    }

    /// <summary>
    /// Creates the chapter progress table when the database predates it. Chapters are marked in
    /// their own right now, so a chapter with no topics listed can still be finished.
    /// </summary>
    private static async Task EnsureChapterProgressTableAsync(AppDbContext db, ILogger? logger)
    {
        try
        {
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open)
                await conn.OpenAsync();

            using var check = conn.CreateCommand();
            check.CommandText =
                "SELECT COUNT(*) FROM information_schema.tables " +
                "WHERE table_schema = DATABASE() AND LOWER(table_name) = 'studentchapterprogress'";
            var result = await check.ExecuteScalarAsync();
            if (result is not null && Convert.ToInt32(result) > 0) return;

            using var create = conn.CreateCommand();
            create.CommandText = """
                CREATE TABLE StudentChapterProgress (
                    ChapterProgressId INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                    StudentId INT NOT NULL,
                    ChapterId INT NOT NULL,
                    Status VARCHAR(20) NOT NULL DEFAULT 'NotStarted',
                    Remarks VARCHAR(500) NULL,
                    UpdatedDate DATETIME(6) NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
                    UpdatedBy VARCHAR(50) NULL,
                    CONSTRAINT FK_StudentChapterProgress_Students FOREIGN KEY (StudentId) REFERENCES Students(StudentId) ON DELETE CASCADE,
                    CONSTRAINT FK_StudentChapterProgress_Chapters FOREIGN KEY (ChapterId) REFERENCES SyllabusChapters(ChapterId) ON DELETE CASCADE,
                    UNIQUE INDEX IX_StudentChapterProgress_Student_Chapter (StudentId, ChapterId)
                ) CHARACTER SET utf8mb4
                """;
            await create.ExecuteNonQueryAsync();
            logger?.LogInformation("Schema upgrade: created StudentChapterProgress table.");
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Could not create the StudentChapterProgress table; run Database/TuitionManagementDB.mysql.sql manually.");
            throw;
        }
    }

    /// <summary>
    /// Creates the SMS reminder log when the database predates it. One row per student and
    /// month, holding the exact wording that was sent and the delivery result.
    /// </summary>
    private static async Task EnsureSmsReminderTableAsync(AppDbContext db, ILogger? logger)
    {
        try
        {
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open)
                await conn.OpenAsync();

            using (var check = conn.CreateCommand())
            {
                check.CommandText =
                    "SELECT COUNT(*) FROM information_schema.tables " +
                    "WHERE table_schema = DATABASE() AND LOWER(table_name) = 'smsreminders'";
                var result = await check.ExecuteScalarAsync();
                if (result is not null && Convert.ToInt32(result) > 0)
                {
                    // Databases created before channels existed keep their table; patch the column in.
                    await AddColumnIfMissingAsync(db, "SmsReminders", "Channel",
                        "VARCHAR(20) NOT NULL DEFAULT 'SMS'", logger);
                    return;
                }
            }

            using var create = conn.CreateCommand();
            create.CommandText = """
                CREATE TABLE SmsReminders (
                    SmsReminderId INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                    StudentId INT NOT NULL,
                    FeeMonth INT NOT NULL,
                    FeeYear INT NOT NULL,
                    StudentFeeId INT NULL,
                    AmountDue DECIMAL(12,2) NOT NULL DEFAULT 0,
                    MobileNumber VARCHAR(20) NOT NULL,
                    Message VARCHAR(500) NOT NULL,
                    Channel VARCHAR(20) NOT NULL DEFAULT 'SMS',
                    Status VARCHAR(20) NOT NULL,
                    ProviderMessageId VARCHAR(100) NULL,
                    ErrorDetail VARCHAR(500) NULL,
                    SentAtUtc DATETIME(6) NULL,
                    SentBy VARCHAR(50) NULL,
                    CreatedUtc DATETIME(6) NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
                    ModifiedUtc DATETIME(6) NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
                    CONSTRAINT FK_SmsReminders_Students FOREIGN KEY (StudentId) REFERENCES Students(StudentId) ON DELETE CASCADE,
                    CONSTRAINT FK_SmsReminders_StudentFees FOREIGN KEY (StudentFeeId) REFERENCES StudentFees(StudentFeeId) ON DELETE SET NULL,
                    UNIQUE INDEX IX_SmsReminders_Student_Period (StudentId, FeeYear, FeeMonth)
                ) CHARACTER SET utf8mb4
                """;
            await create.ExecuteNonQueryAsync();
            logger?.LogInformation("Schema upgrade: created SmsReminders table.");
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Could not create the SmsReminders table; run Database/TuitionManagementDB.mysql.sql manually.");
            throw;
        }
    }

    /// <summary>
    /// Adds columns introduced after the original schema. Both provisioning paths
    /// (script or EnsureCreated) leave an existing database untouched, so new
    /// columns are patched in additively here.
    /// </summary>
    private static async Task EnsureFeeColumnsAsync(AppDbContext db, ILogger? logger)
    {
        await AddColumnIfMissingAsync(db, "Subjects", "Fee",
            "DECIMAL(12,2) NOT NULL DEFAULT 0", logger);
        await AddColumnIfMissingAsync(db, "StudentSubjects", "Fee",
            "DECIMAL(12,2) NULL", logger);
        await AddColumnIfMissingAsync(db, "Subjects", "Board",
            "VARCHAR(20) NOT NULL DEFAULT 'CBSE'", logger);
        await AddColumnIfMissingAsync(db, "Syllabus", "Board",
            "VARCHAR(20) NOT NULL DEFAULT 'CBSE'", logger);
        await AddColumnIfMissingAsync(db, "StudentTopicProgress", "Remarks",
            "VARCHAR(500) NULL", logger);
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
                check.CommandText =
                    "SELECT COUNT(*) FROM information_schema.columns " +
                    "WHERE table_schema = DATABASE() AND table_name = @table AND column_name = @column";
                var pTable = check.CreateParameter();
                pTable.ParameterName = "@table";
                pTable.Value = table;
                check.Parameters.Add(pTable);
                var pColumn = check.CreateParameter();
                pColumn.ParameterName = "@column";
                pColumn.Value = column;
                check.Parameters.Add(pColumn);

                var count = await check.ExecuteScalarAsync();
                if (count is not null && count is not DBNull && Convert.ToInt32(count) > 0) return;
            }

            using var alter = conn.CreateCommand();
            alter.CommandText = $"ALTER TABLE `{table}` ADD COLUMN `{column}` {definition}";
            await alter.ExecuteNonQueryAsync();
            logger?.LogInformation("Schema upgrade: added {Table}.{Column}.", table, column);
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Could not add column {Table}.{Column}; run Database/TuitionManagementDB.mysql.sql manually.", table, column);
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
            cmd.CommandText =
                "SELECT COUNT(*) FROM information_schema.tables " +
                "WHERE table_schema = DATABASE() AND table_name = 'Users'";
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
