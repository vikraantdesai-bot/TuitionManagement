using Microsoft.Extensions.Logging;

namespace TuitionManagement.Services.Logging;

/// <summary>Bridges Microsoft.Extensions.Logging into <see cref="AppLog"/>'s rolling file.</summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new FileLogger(categoryName);
    public void Dispose() { }
}

public sealed class FileLogger : ILogger
{
    private readonly string _category;
    public FileLogger(string category) => _category = Shorten(category);

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;
        AppLog.Write(logLevel, _category, formatter(state, exception), exception);
    }

    // Keep categories readable: "Microsoft.EntityFrameworkCore.Database.Command" -> "EF.Database.Command".
    private static string Shorten(string category)
    {
        if (category.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal))
            return "EF" + category.Substring("Microsoft.EntityFrameworkCore".Length);
        if (category.StartsWith("Microsoft.", StringComparison.Ordinal))
            return category.Substring("Microsoft.".Length);
        var idx = category.LastIndexOf('.');
        return idx >= 0 && idx < category.Length - 1 ? category.Substring(idx + 1) : category;
    }
}
