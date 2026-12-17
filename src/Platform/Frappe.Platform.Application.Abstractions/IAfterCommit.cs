namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// The post-commit hook. Work counted inside a unit of work is recorded here, so a rolled-back change is never
/// counted. Outside a unit of work the action runs immediately.
/// </summary>
public interface IAfterCommit
{
    void Run(Action action);

    /// <summary>The same for work that awaits. The trigger does not answer until it ends, and its failure is only logged.</summary>
    ValueTask RunAsync(Func<CancellationToken, ValueTask> action, CancellationToken cancellationToken);
}
