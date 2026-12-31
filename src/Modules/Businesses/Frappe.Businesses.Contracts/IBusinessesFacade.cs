using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Contracts;

/// <summary>
/// What other modules may read of the business of the work, in memory: it is always the tenant, so nobody says which
/// one. It is the present moment and part of it is personal, so whoever asks uses it and forgets it. Do not store, log,
/// cache or publish it.
/// </summary>
public interface IBusinessesFacade
{
    /// <summary>
    /// Whether it works now, and what it says of itself. A business that is archived or erased is not found: nobody
    /// enters it.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<Result<BusinessFacts>> GetAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The ids of its owners, the primary one first. Who they are is asked to the module Identity. It answers of an
    /// archived business too: what happened before is still told to them. One that was erased has none.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<Result<IReadOnlyList<Guid>>> ListOwnersAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The logo that its mails carry, in PNG; <see langword="null"/> when it has none. Also of an archived business, as
    /// its owners.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<Result<ReadOnlyMemory<byte>?>> GetMailLogoAsync(CancellationToken cancellationToken);
}
