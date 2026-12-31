using Frappe.Platform.Primitives;

namespace Frappe.Platform.Triggers;

/// <summary>One open transaction. Disposing it without committing rolls it back.</summary>
public interface IUnitOfWorkSession : IAsyncDisposable
{
    /// <summary>
    /// Runs publishers over the pending domain events, writes the outbox rows and increments aggregate versions.
    /// Returns the typed error of a named constraint violation, or <see langword="null"/>.
    /// </summary>
    ValueTask<Error?> FlushAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Runs a part of the work and flushes it, before the rest of the unit of work. What it read is forgotten then, and what was read before
    /// it stays. It throws when something was changed already: it would be flushed with it.
    /// </summary>
    /// <typeparam name="T">The full result type of the work.</typeparam>
    /// <param name="work">The part.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    ValueTask<T> RunPartAsync<T>(Func<CancellationToken, ValueTask<T>> work, CancellationToken cancellationToken)
        where T : IOutcome<T>;

    /// <summary>Commits. Returns the typed error of a named constraint violation, or <see langword="null"/>.</summary>
    ValueTask<Error?> CommitAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Rolls back. Whoever ends a run with it passes no token of the caller: one who left would take the answer with
    /// them, and with it what the audit has to be told.
    /// </summary>
    ValueTask RollbackAsync(CancellationToken cancellationToken);
}
