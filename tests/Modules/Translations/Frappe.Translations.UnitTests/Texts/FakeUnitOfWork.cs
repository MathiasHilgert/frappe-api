using Frappe.Platform.Application.Abstractions;

namespace Frappe.Translations.UnitTests.Texts;

/// <summary>What waits for the commit: it runs at once when no unit of work is open.</summary>
internal sealed class FakeUnitOfWork : IAfterCommit
{
    public bool IsOpen { get; set; }

    public void Run(Action action)
    {
        if (!IsOpen)
            action();
    }

    public ValueTask RunAsync(Func<CancellationToken, ValueTask> action, CancellationToken cancellationToken) =>
        IsOpen ? ValueTask.CompletedTask : action(cancellationToken);
}
