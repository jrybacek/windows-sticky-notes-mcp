using Microsoft.Extensions.Logging;

namespace StickyNotes.Mcp.Logging;

internal sealed class StderrLogger<T>(TextWriter errorWriter, Lock syncRoot) : ILogger<T>
{
    private static readonly string CategoryName = typeof(T).FullName ?? typeof(T).Name;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    public bool IsEnabled(LogLevel logLevel)
    {
        return logLevel != LogLevel.None;
    }

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel))
        {
            return;
        }

        var message = formatter(state, exception);

        lock (syncRoot)
        {
            errorWriter.WriteLine($"{GetLevelPrefix(logLevel)}: {CategoryName}[{eventId.Id}] {message}");

            if (exception is not null)
            {
                errorWriter.WriteLine(exception.ToString());
            }

            errorWriter.Flush();
        }
    }

    private static string GetLevelPrefix(LogLevel logLevel)
    {
        return logLevel switch
        {
            LogLevel.Trace => "trce",
            LogLevel.Debug => "dbug",
            LogLevel.Information => "info",
            LogLevel.Warning => "warn",
            LogLevel.Error => "fail",
            LogLevel.Critical => "crit",
            _ => "info"
        };
    }
}
