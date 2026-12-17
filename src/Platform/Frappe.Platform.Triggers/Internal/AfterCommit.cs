using Frappe.Platform.Application.Abstractions;

namespace Frappe.Platform.Triggers.Internal;

internal sealed class AfterCommit(ExecutionState state) : IAfterCommit
{
    public void Run(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        state.AfterCommit(action);
    }

    public ValueTask RunAsync(Func<CancellationToken, ValueTask> action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);
        return state.AfterCommitAsync(action, cancellationToken);
    }
}
