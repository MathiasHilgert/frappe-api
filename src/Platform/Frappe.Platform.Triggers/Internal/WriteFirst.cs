using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Triggers.Internal;

internal sealed class WriteFirst(ExecutionState state) : IWriteFirst
{
    public async ValueTask<T> RunAsync<T>(
        Func<CancellationToken, ValueTask<T>> work,
        CancellationToken cancellationToken
    )
        where T : IOutcome<T>
    {
        ArgumentNullException.ThrowIfNull(work);
        if (state.Session is not { } session)
            throw new InvalidOperationException("No unit of work is open, so there is no rest to write this before.");

        state.IsWritingFirst = true;
        try
        {
            return await session.RunPartAsync(work, cancellationToken);
        }
        finally
        {
            state.IsWritingFirst = false;
        }
    }
}
