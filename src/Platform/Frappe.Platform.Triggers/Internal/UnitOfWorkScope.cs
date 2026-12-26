using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Triggers.Internal;

internal sealed class UnitOfWorkScope(
    IServiceProvider scope,
    ExecutionState state,
    IUnitOfWorkFactory factory,
    IInbox? inbox = null
) : IUnitOfWorkScope
{
    public async ValueTask<T> RunAsync<T>(
        Func<CancellationToken, ValueTask<T>> work,
        bool writesInbox,
        CancellationToken cancellationToken
    )
        where T : IOutcome<T>
    {
        ArgumentNullException.ThrowIfNull(work);
        if (state.Session is not null)
        {
            throw new InvalidOperationException(
                "A unit of work is already open. IUnitOfWorkScope is only for handlers marked [ExternalEffect]."
            );
        }

        var session = await factory.BeginAsync(scope, new(state.TenantId, ReadOnly: false), cancellationToken);
        await using (session)
        {
            state.Attach(session);
            try
            {
                var result = await work(cancellationToken);
                if (result.IsFailure)
                {
                    await session.RollbackAsync(CancellationToken.None);
                    return result;
                }

                var error = await session.FlushAsync(cancellationToken);
                if (error is null && writesInbox && inbox is not null && state.InboxKey is { } key)
                {
                    // A concurrent delivery already committed this work: discard ours and answer as it did.
                    if (!await inbox.RecordAsync(key, cancellationToken))
                    {
                        await session.RollbackAsync(CancellationToken.None);
                        return result;
                    }
                }

                error ??= await session.CommitAsync(cancellationToken);
                if (error is not null)
                {
                    await session.RollbackAsync(CancellationToken.None);
                    return T.Failure(error);
                }

                await state.RunAfterCommitAsync();
                return result;
            }
            finally
            {
                state.Detach();
            }
        }
    }
}
