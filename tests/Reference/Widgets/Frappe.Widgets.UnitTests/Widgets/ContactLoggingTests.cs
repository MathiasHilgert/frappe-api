using Microsoft.Extensions.Logging;

namespace Frappe.Widgets.UnitTests.Widgets;

/// <summary>An address that reaches a log by mistake is not in it: neither in the text nor in what a backend stores.</summary>
public sealed class ContactLoggingTests
{
    [Test]
    public async Task PersonalValueInALog_LeavesNoTrace_InTheMessageNorInItsState()
    {
        CapturingLogger logger = new();
        var contact = ContactEmail.Create("ada@example.com").Value;

#pragma warning disable CA1848, CA1873, CA2254 // The careless call is the point: a generated logger would hide nothing more.
        logger.LogInformation("Contact is {Contact}", contact);
        using (logger.BeginScope(new Dictionary<string, object>(StringComparer.Ordinal) { ["Contact"] = contact }))
            logger.LogError(new InvalidOperationException($"Failed for {contact}"), "Failed for {Contacts}", [contact]);
#pragma warning restore CA1848, CA1873, CA2254

        await Assert.That(logger.Written).IsNotEmpty();
        await Assert.That(string.Join('\n', logger.Written)).DoesNotContain("ada");
        await Assert.That(string.Join('\n', logger.Written)).Contains("***");
    }

    /// <summary>Writes whatever it gets the way a console and an exporter do: the text, and each value by name.</summary>
    private sealed class CapturingLogger : ILogger
    {
        public List<string> Written { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            Values(state);
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            Written.Add(formatter(state, exception) + exception);
            Values(state);
        }

        private void Values(object? state)
        {
            foreach (var (name, value) in (IEnumerable<KeyValuePair<string, object?>>)state!)
                Written.Add($"{name}={value}");
        }
    }
}
