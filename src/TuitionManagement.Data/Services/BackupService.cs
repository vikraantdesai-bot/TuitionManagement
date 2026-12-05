using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using TuitionManagement.Data;

namespace TuitionManagement.Services;

/// <summary>
/// Writes a mysqldump-style script of the whole database: every table's structure and rows,
/// then views, stored procedures, functions and triggers. Runs over the app's own MySQL
/// connection, so the server does not need the mysqldump tool installed.
///
/// Restore with the mysql client or MySQL Workbench (the script uses DELIMITER for routines):
///   mysql -u root -p &lt; TuitionManagementDB-backup.sql
/// </summary>
public sealed partial class BackupService : IBackupService
{
    // Rows are grouped into multi-row INSERTs; a statement is closed once it passes this size,
    // well under MySQL's default max_allowed_packet (64 MB).
    private const int MaxInsertLength = 1024 * 1024;

    private readonly AppDbContext _db;

    public BackupService(AppDbContext db) => _db = db;

    public async Task<DatabaseBackup> CreateBackupAsync(CancellationToken ct = default)
    {
        var connectionString = _db.Database.GetConnectionString()
            ?? throw new InvalidOperationException("No database connection string is configured.");

        // A connection of its own: the desktop build shares one DbContext across the whole app.
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync(ct);
        var database = connection.Database;
        if (string.IsNullOrWhiteSpace(database))
            throw new InvalidOperationException("The connection string does not name a database.");

        var backup = new DatabaseBackup
        {
            FileName = $"{database}-backup-{DateTime.Now:yyyyMMdd-HHmmss}.sql",
        };

        using var buffer = new MemoryStream();
        await using (var w = new StreamWriter(buffer, new UTF8Encoding(false), leaveOpen: true) { NewLine = "\n" })
        {
            // Same as mysqldump --single-transaction: every table is read from one consistent snapshot.
            await ExecuteAsync(connection, "SET SESSION TRANSACTION ISOLATION LEVEL REPEATABLE READ", ct);
            await ExecuteAsync(connection, "START TRANSACTION WITH CONSISTENT SNAPSHOT", ct);
            var serverVersion = await ScalarAsync(connection, "SELECT VERSION()", ct);

            await w.WriteLineAsync($"-- Veers Academy database backup");
            await w.WriteLineAsync($"-- Database: {database}");
            await w.WriteLineAsync($"-- MySQL server: {serverVersion}");
            await w.WriteLineAsync($"-- Created: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            await w.WriteLineAsync("-- Contents: tables with data, views, stored procedures, functions, triggers");
            await w.WriteLineAsync();
            await w.WriteLineAsync("SET NAMES utf8mb4;");
            await w.WriteLineAsync("SET @OLD_FOREIGN_KEY_CHECKS=@@FOREIGN_KEY_CHECKS, FOREIGN_KEY_CHECKS=0;");
            await w.WriteLineAsync("SET @OLD_UNIQUE_CHECKS=@@UNIQUE_CHECKS, UNIQUE_CHECKS=0;");
            await w.WriteLineAsync("SET @OLD_SQL_MODE=@@SQL_MODE, SQL_MODE='NO_AUTO_VALUE_ON_ZERO';");
            await w.WriteLineAsync("SET @OLD_TIME_ZONE=@@TIME_ZONE, TIME_ZONE='+00:00';");
            await w.WriteLineAsync();
            await w.WriteLineAsync($"CREATE DATABASE IF NOT EXISTS {Q(database)} /*!40100 DEFAULT CHARACTER SET utf8mb4 */;");
            await w.WriteLineAsync($"USE {Q(database)};");
            await w.WriteLineAsync();

            // TIMESTAMP values come back in the session time zone; pin it to match the header.
            await ExecuteAsync(connection, "SET time_zone = '+00:00'", ct);

            // ---- Tables (structure + data) ----
            var tables = await ListAsync(connection,
                "SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA = @db AND TABLE_TYPE = 'BASE TABLE' ORDER BY TABLE_NAME",
                database, ct);
            foreach (var table in tables)
            {
                ct.ThrowIfCancellationRequested();
                backup.Rows += await WriteTableAsync(w, connection, database, table, ct);
                backup.Tables++;
            }

            // ---- Views (after every table they could select from) ----
            var viewNames = await ListAsync(connection,
                "SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA = @db AND TABLE_TYPE = 'VIEW' ORDER BY TABLE_NAME",
                database, ct);
            var views = new List<(string Name, string Sql)>();
            foreach (var view in viewNames)
                views.Add((view, await ShowCreateAsync(connection, $"SHOW CREATE VIEW {Q(view)}", "Create View", ct) ?? string.Empty));
            foreach (var (name, sql) in OrderByDependency(views))
            {
                await w.WriteLineAsync("--");
                await w.WriteLineAsync($"-- View {Q(name)}");
                await w.WriteLineAsync("--");
                await w.WriteLineAsync($"DROP VIEW IF EXISTS {Q(name)};");
                await w.WriteLineAsync($"DROP TABLE IF EXISTS {Q(name)};");
                await w.WriteLineAsync(StripDefiner(sql) + ";");
                await w.WriteLineAsync();
                backup.Views++;
            }

            // ---- Stored procedures and functions ----
            var routines = await QueryPairsAsync(connection,
                "SELECT ROUTINE_NAME, ROUTINE_TYPE FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA = @db ORDER BY ROUTINE_TYPE, ROUTINE_NAME",
                database, ct);
            foreach (var (name, type) in routines)
            {
                var isFunction = string.Equals(type, "FUNCTION", StringComparison.OrdinalIgnoreCase);
                var keyword = isFunction ? "FUNCTION" : "PROCEDURE";
                var sql = await ShowCreateAsync(connection, $"SHOW CREATE {keyword} {Q(name)}",
                    isFunction ? "Create Function" : "Create Procedure", ct);

                await w.WriteLineAsync("--");
                await w.WriteLineAsync($"-- {(isFunction ? "Function" : "Procedure")} {Q(name)}");
                await w.WriteLineAsync("--");
                if (string.IsNullOrEmpty(sql))
                {
                    // MySQL hides the body unless the account owns the routine or has SHOW_ROUTINE / SELECT on mysql.proc.
                    await w.WriteLineAsync($"-- SKIPPED: the database account is not allowed to read the definition of {Q(name)}.");
                    await w.WriteLineAsync();
                    continue;
                }
                await w.WriteLineAsync($"DROP {keyword} IF EXISTS {Q(name)};");
                await w.WriteLineAsync("DELIMITER ;;");
                await w.WriteLineAsync(StripDefiner(sql) + " ;;");
                await w.WriteLineAsync("DELIMITER ;");
                await w.WriteLineAsync();
                if (isFunction) backup.Functions++; else backup.Procedures++;
            }

            // ---- Triggers (last, so they do not fire while the rows above are restored) ----
            var triggers = await ListAsync(connection,
                "SELECT TRIGGER_NAME FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA = @db ORDER BY EVENT_OBJECT_TABLE, ACTION_ORDER",
                database, ct);
            foreach (var trigger in triggers)
            {
                var sql = await ShowCreateAsync(connection, $"SHOW CREATE TRIGGER {Q(trigger)}", "SQL Original Statement", ct);
                if (string.IsNullOrEmpty(sql)) continue;
                await w.WriteLineAsync("--");
                await w.WriteLineAsync($"-- Trigger {Q(trigger)}");
                await w.WriteLineAsync("--");
                await w.WriteLineAsync($"DROP TRIGGER IF EXISTS {Q(trigger)};");
                await w.WriteLineAsync("DELIMITER ;;");
                await w.WriteLineAsync(StripDefiner(sql) + " ;;");
                await w.WriteLineAsync("DELIMITER ;");
                await w.WriteLineAsync();
                backup.Triggers++;
            }

            await ExecuteAsync(connection, "COMMIT", ct);

            await w.WriteLineAsync("SET TIME_ZONE=@OLD_TIME_ZONE;");
            await w.WriteLineAsync("SET SQL_MODE=@OLD_SQL_MODE;");
            await w.WriteLineAsync("SET FOREIGN_KEY_CHECKS=@OLD_FOREIGN_KEY_CHECKS;");
            await w.WriteLineAsync("SET UNIQUE_CHECKS=@OLD_UNIQUE_CHECKS;");
            await w.WriteLineAsync();
            await w.WriteLineAsync($"-- Backup complete: {backup.Summary}");
        }

        backup.Content = buffer.ToArray();
        return backup;
    }

    private static async Task<long> WriteTableAsync(StreamWriter w, MySqlConnection connection, string database, string table, CancellationToken ct)
    {
        var create = await ShowCreateAsync(connection, $"SHOW CREATE TABLE {Q(table)}", "Create Table", ct)
            ?? throw new InvalidOperationException($"Could not read the structure of table {table}.");

        await w.WriteLineAsync("--");
        await w.WriteLineAsync($"-- Table {Q(table)}");
        await w.WriteLineAsync("--");
        await w.WriteLineAsync($"DROP TABLE IF EXISTS {Q(table)};");
        await w.WriteLineAsync(create + ";");
        await w.WriteLineAsync();

        // Generated columns are computed by MySQL and cannot be inserted.
        var columns = new List<(string Name, string Type)>();
        await using (var cmd = new MySqlCommand(
            "SELECT COLUMN_NAME, DATA_TYPE FROM information_schema.COLUMNS " +
            "WHERE TABLE_SCHEMA = @db AND TABLE_NAME = @t AND (GENERATION_EXPRESSION IS NULL OR GENERATION_EXPRESSION = '') " +
            "ORDER BY ORDINAL_POSITION", connection))
        {
            cmd.Parameters.AddWithValue("@db", database);
            cmd.Parameters.AddWithValue("@t", table);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                columns.Add((reader.GetString(0), reader.GetString(1).ToLowerInvariant()));
        }
        if (columns.Count == 0) return 0;

        // Temporal columns are read as text: exact round-trip, and zero dates do not throw.
        var select = string.Join(", ", columns.Select(c => c.Type switch
        {
            "date" or "datetime" or "timestamp" or "time" or "year" => $"CAST({Q(c.Name)} AS CHAR)",
            "bit" => $"{Q(c.Name)} + 0",
            _ => Q(c.Name),
        }));
        var insertPrefix = $"INSERT INTO {Q(table)} ({string.Join(", ", columns.Select(c => Q(c.Name)))}) VALUES\n";

        long rows = 0;
        var statement = new StringBuilder();
        await using (var cmd = new MySqlCommand($"SELECT {select} FROM {Q(table)}", connection) { CommandTimeout = 0 })
        await using (var reader = await cmd.ExecuteReaderAsync(ct))
        {
            var values = new StringBuilder();
            while (await reader.ReadAsync(ct))
            {
                values.Clear().Append('(');
                for (var i = 0; i < columns.Count; i++)
                {
                    if (i > 0) values.Append(',');
                    AppendValue(values, reader.IsDBNull(i) ? null : reader.GetValue(i), columns[i].Type);
                }
                values.Append(')');

                if (statement.Length == 0)
                    statement.Append(insertPrefix);
                else
                    statement.Append(",\n");
                statement.Append(values);
                rows++;

                if (statement.Length >= MaxInsertLength)
                {
                    await w.WriteLineAsync(statement.Append(';'));
                    statement.Clear();
                }
            }
        }
        if (statement.Length > 0)
            await w.WriteLineAsync(statement.Append(';'));

        await w.WriteLineAsync($"-- {rows:N0} row(s)");
        await w.WriteLineAsync();
        return rows;
    }

    private static void AppendValue(StringBuilder sb, object? value, string dataType)
    {
        switch (value)
        {
            case null:
                sb.Append("NULL");
                break;
            case bool b:
                sb.Append(b ? '1' : '0');
                break;
            case byte[] bytes:
                if (bytes.Length == 0) { sb.Append("''"); break; }
                sb.Append("0x").Append(Convert.ToHexString(bytes));
                break;
            case float f:
                sb.Append(f.ToString("R", CultureInfo.InvariantCulture));
                break;
            case double d:
                sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                break;
            case decimal or sbyte or byte or short or ushort or int or uint or long or ulong:
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                break;
            case DateTime dt:
                // Only reached for types not cast to text above; keep full precision.
                AppendString(sb, dt.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture));
                break;
            case TimeSpan ts:
                AppendString(sb, ts.ToString(@"hh\:mm\:ss\.ffffff", CultureInfo.InvariantCulture));
                break;
            case Guid g:
                AppendString(sb, g.ToString());
                break;
            default:
                AppendString(sb, Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
                break;
        }
    }

    /// <summary>Single-quoted MySQL string literal with the same escapes mysqldump uses.</summary>
    private static void AppendString(StringBuilder sb, string text)
    {
        sb.Append('\'');
        foreach (var ch in text)
        {
            switch (ch)
            {
                case '\\': sb.Append(@"\\"); break;
                case '\'': sb.Append(@"\'"); break;
                case '\0': sb.Append(@"\0"); break;
                case '\n': sb.Append(@"\n"); break;
                case '\r': sb.Append(@"\r"); break;
                case '\x1a': sb.Append(@"\Z"); break;
                default: sb.Append(ch); break;
            }
        }
        sb.Append('\'');
    }

    /// <summary>Views can select from other views: emit each one after the views it names.</summary>
    private static IEnumerable<(string Name, string Sql)> OrderByDependency(List<(string Name, string Sql)> views)
    {
        var pending = new List<(string Name, string Sql)>(views);
        while (pending.Count > 0)
        {
            var ready = pending.FirstOrDefault(v =>
                !pending.Any(other => other.Name != v.Name &&
                                      v.Sql.Contains(Q(other.Name), StringComparison.OrdinalIgnoreCase)));
            // A cycle cannot exist in MySQL, but never loop forever on an odd definition.
            if (ready.Name is null) ready = pending[0];
            pending.Remove(ready);
            yield return ready;
        }
    }

    /// <summary>
    /// Drops DEFINER=`user`@`host` so the script restores on a server without that account;
    /// the objects are then owned by whoever runs the restore.
    /// </summary>
    private static string StripDefiner(string sql) => DefinerPattern().Replace(sql, string.Empty);

    [GeneratedRegex(@"DEFINER\s*=\s*(`[^`]*`|'[^']*'|\S+)@(`[^`]*`|'[^']*'|\S+)\s*", RegexOptions.IgnoreCase)]
    private static partial Regex DefinerPattern();

    private static string Q(string identifier) => "`" + identifier.Replace("`", "``") + "`";

    private static async Task ExecuteAsync(MySqlConnection connection, string sql, CancellationToken ct)
    {
        await using var cmd = new MySqlCommand(sql, connection);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<string?> ScalarAsync(MySqlConnection connection, string sql, CancellationToken ct)
    {
        await using var cmd = new MySqlCommand(sql, connection);
        return Convert.ToString(await cmd.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture);
    }

    private static async Task<List<string>> ListAsync(MySqlConnection connection, string sql, string database, CancellationToken ct)
    {
        var result = new List<string>();
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@db", database);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            result.Add(reader.GetString(0));
        return result;
    }

    private static async Task<List<(string, string)>> QueryPairsAsync(MySqlConnection connection, string sql, string database, CancellationToken ct)
    {
        var result = new List<(string, string)>();
        await using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@db", database);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            result.Add((reader.GetString(0), reader.GetString(1)));
        return result;
    }

    /// <summary>Reads one named column of a SHOW CREATE result; null when MySQL withholds it.</summary>
    private static async Task<string?> ShowCreateAsync(MySqlConnection connection, string sql, string column, CancellationToken ct)
    {
        await using var cmd = new MySqlCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }
}
