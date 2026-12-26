using Microsoft.Extensions.Logging;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>Keeps what the pipeline logs, in order.</summary>
internal sealed class CapturedLogs : ILoggerProvider
{
    public List<CapturedLog> Entries { get; } = [];

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, Entries);

    public void Dispose() { }

    private sealed class Logger(string category, List<CapturedLog> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => entries.Add(new(category, logLevel, formatter(state, exception)));
    }
}
