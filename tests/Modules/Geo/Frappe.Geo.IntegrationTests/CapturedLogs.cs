using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Frappe.Geo.IntegrationTests;

/// <summary>
/// Everything the host logs while a test listens, at every level and from every category: the message, each named
/// value and the exception. It is how a test says that something was never logged.
/// </summary>
internal sealed class CapturedLogs : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _lines = new();
    private volatile bool _isListening;

    /// <summary>What was logged since <see cref="Listen"/>.</summary>
    public string Text => string.Join('\n', _lines);

    public int Count => _lines.Count;

    public void Listen()
    {
        _lines.Clear();
        _isListening = true;
    }

    public void Stop() => _isListening = false;

    public ILogger CreateLogger(string categoryName) => new Category(this, categoryName);

    public void Dispose() => Stop();

    private sealed class Category(CapturedLogs logs, string name) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logs._isListening;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            if (!logs._isListening)
                return;

            StringBuilder line = new($"{logLevel} {name}: {formatter(state, exception)}");
            if (state is IEnumerable<KeyValuePair<string, object?>> values)
                foreach (var (key, value) in values)
                    line.Append(CultureInfo.InvariantCulture, $" [{key}={value}]");

            if (exception is not null)
                line.Append(' ').Append(exception);

            logs._lines.Enqueue(line.ToString());
        }
    }
}
