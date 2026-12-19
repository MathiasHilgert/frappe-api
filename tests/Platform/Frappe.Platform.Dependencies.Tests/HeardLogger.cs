using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Dependencies.Tests;

/// <summary>A logger that keeps what it is told, at the levels the test leaves on.</summary>
internal sealed class HeardLogger<T> : ILogger<T>
{
    public LogLevel Lowest { get; set; } = LogLevel.Trace;

    public List<(LogLevel Level, string Text)> Heard { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= Lowest;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    ) => Heard.Add((logLevel, formatter(state, exception)));
}
