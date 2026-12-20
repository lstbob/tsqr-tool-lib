using Microsoft.Extensions.Logging;

namespace TSQR.ToolLibrary.Domain.UnitTests;

internal sealed class RecordingLogger<T> : ILogger<T>
{
    private readonly object gate = new();
    private readonly List<LogEntry> entries = [];

    public IReadOnlyList<LogEntry> Entries
    {
        get
        {
            lock (gate)
                return [.. entries];
        }
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        lock (gate)
            entries.Add(new LogEntry(logLevel, exception, formatter(state, exception)));
    }

    internal sealed record LogEntry(LogLevel Level, Exception? Exception, string Message);
}
