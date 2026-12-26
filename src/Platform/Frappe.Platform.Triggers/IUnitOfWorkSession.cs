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

    /// <summary>Commits. Returns the typed error of a named constraint violation, or <see langword="null"/>.</summary>
    ValueTask<Error?> CommitAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Rolls back. Whoever ends a run with it passes no token of the caller: one who left would take the answer with
    /// them, and with it what the audit has to be told.
    /// </summary>
    ValueTask RollbackAsync(CancellationToken cancellationToken);
}
