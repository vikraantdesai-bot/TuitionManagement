using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace TuitionManagement.Services.Logging;

/// <summary>One log record, parsed back from the on-disk format for display in the Logs screen.</summary>
public sealed record LogEntry(DateTime Timestamp, LogLevel Level, string Category, string Message, string? Detail)
{
    public string Time => Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public string LevelShort => Level switch
    {
        LogLevel.Trace => "TRACE",
        LogLevel.Debug => "DEBUG",
        LogLevel.Information => "INFO",
        LogLevel.Warning => "WARN",
        LogLevel.Error => "ERROR",
        LogLevel.Critical => "FATAL",
        _ => "LOG"
    };
}

/// <summary>
/// Application-wide file logger. Writes rolling daily text files under the app-data Logs folder
/// and keeps the newest entries available for the in-app Logs screen. Used directly for app
/// activity/errors and indirectly (via <see cref="FileLoggerProvider"/>) for framework, EF Core
/// and HTTP traces.
/// </summary>
public static class AppLog
{
    private const int RetentionDays = 14;
    private const int MaxReadEntries = 1500;

    private static readonly object FileLock = new();
    private static readonly Regex LineHead = new(
        @"^(?<ts>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}) \[(?<lvl>[A-Z]+)\] \[(?<cat>[^\]]*)\] (?<msg>.*)$",
        RegexOptions.Compiled);

    private static bool _configured;

    public static string Directory { get; private set; } = Path.Combine(Path.GetTempPath(), "TuitionManagement-Logs");

    /// <summary>
    /// Logger factory handed to the local EF Core DbContext so SQL commands and EF warnings land
    /// in the same file. Kept separate from the DI logger factory because the desktop DbContext is
    /// built before the host's LoggerFactory is available.
    /// </summary>
    public static ILoggerFactory EfLoggerFactory { get; } = LoggerFactory.Create(b =>
    {
        b.AddProvider(new FileLoggerProvider());
        b.SetMinimumLevel(LogLevel.Information);
        b.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
        b.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Information);
    });

    public static void Configure(string directory)
    {
        Directory = directory;
        try
        {
            System.IO.Directory.CreateDirectory(directory);
            _configured = true;
            CleanupOldFiles();
        }
        catch
        {
            _configured = false;
        }
    }

    public static void Info(string category, string message) => Write(LogLevel.Information, category, message, null);
    public static void Warn(string category, string message) => Write(LogLevel.Warning, category, message, null);
    public static void Error(string category, string message, Exception? ex = null) => Write(LogLevel.Error, category, message, ex);

    public static void Write(LogLevel level, string category, string message, Exception? exception)
    {
        if (!_configured) return;

        var sb = new StringBuilder();
        sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
          .Append(" [").Append(Short(level)).Append("] [").Append(category).Append("] ")
          .Append(OneLine(message));
        if (exception is not null)
            sb.Append(Environment.NewLine).Append(exception);

        try
        {
            lock (FileLock)
            {
                System.IO.Directory.CreateDirectory(Directory);
                File.AppendAllText(TodayFile(), sb.ToString() + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch
        {
            // Logging must never take the app down.
        }
    }

    /// <summary>Reads recent entries (newest first) from the rolling files, optionally filtered by minimum level.</summary>
    public static IReadOnlyList<LogEntry> Read(LogLevel? minimumLevel = null, int days = 3)
    {
        var entries = new List<LogEntry>();
        try
        {
            foreach (var file in RecentFiles(days))
                ParseFile(file, entries);
        }
        catch
        {
            // Ignore read errors; show what we have.
        }

        IEnumerable<LogEntry> q = entries;
        if (minimumLevel is { } min)
            q = q.Where(e => e.Level >= min);

        return q.OrderByDescending(e => e.Timestamp).Take(MaxReadEntries).ToList();
    }

    /// <summary>Empties today's log file. Older days are left intact.</summary>
    public static void ClearToday()
    {
        try
        {
            lock (FileLock)
            {
                var f = TodayFile();
                if (File.Exists(f)) File.WriteAllText(f, string.Empty, Encoding.UTF8);
            }
        }
        catch
        {
        }
    }

    public static string TodayFile() => Path.Combine(Directory, $"log-{DateTime.Now:yyyy-MM-dd}.txt");

    private static IEnumerable<string> RecentFiles(int days)
    {
        if (!System.IO.Directory.Exists(Directory)) yield break;
        for (var i = 0; i < days; i++)
        {
            var f = Path.Combine(Directory, $"log-{DateTime.Now.AddDays(-i):yyyy-MM-dd}.txt");
            if (File.Exists(f)) yield return f;
        }
    }

    private static void ParseFile(string file, List<LogEntry> sink)
    {
        LogEntry? current = null;
        var detail = new StringBuilder();

        void Flush()
        {
            if (current is null) return;
            sink.Add(detail.Length > 0
                ? current with { Detail = detail.ToString().TrimEnd() }
                : current);
            detail.Clear();
            current = null;
        }

        foreach (var raw in File.ReadLines(file))
        {
            var m = LineHead.Match(raw);
            if (m.Success)
            {
                Flush();
                current = new LogEntry(
                    DateTime.ParseExact(m.Groups["ts"].Value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None),
                    FromShort(m.Groups["lvl"].Value),
                    m.Groups["cat"].Value,
                    m.Groups["msg"].Value,
                    null);
            }
            else if (current is not null)
            {
                detail.AppendLine(raw);
            }
        }
        Flush();
    }

    private static void CleanupOldFiles()
    {
        try
        {
            var cutoff = DateTime.Now.AddDays(-RetentionDays);
            foreach (var f in System.IO.Directory.GetFiles(Directory, "log-*.txt"))
            {
                var name = Path.GetFileNameWithoutExtension(f); // log-yyyy-MM-dd
                var datePart = name.Substring(4);
                if (DateTime.TryParseExact(datePart, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                    && d < cutoff)
                    File.Delete(f);
            }
        }
        catch
        {
        }
    }

    private static string OneLine(string s) => s.Replace("\r", " ").Replace("\n", " ");

    private static string Short(LogLevel level) => level switch
    {
        LogLevel.Trace => "TRACE",
        LogLevel.Debug => "DEBUG",
        LogLevel.Information => "INFO",
        LogLevel.Warning => "WARN",
        LogLevel.Error => "ERROR",
        LogLevel.Critical => "FATAL",
        _ => "LOG"
    };

    private static LogLevel FromShort(string s) => s switch
    {
        "TRACE" => LogLevel.Trace,
        "DEBUG" => LogLevel.Debug,
        "INFO" => LogLevel.Information,
        "WARN" => LogLevel.Warning,
        "ERROR" => LogLevel.Error,
        "FATAL" => LogLevel.Critical,
        _ => LogLevel.Information
    };
}
