using Frappe.Platform.Primitives;

namespace Frappe.Branches.Contracts;

/// <summary>
/// What other modules may read of the branches of the business of the work, in memory: it is always the tenant, so nobody says which
/// one. The address, the contact and the places of the stops are never told: they may be of a person.
/// </summary>
public interface IBranchesFacade
{
    /// <summary>The most branches of a page.</summary>
    const int MaxPage = 100;

    /// <summary>
    /// The ones in service, in an order that does not change. It is how a new reader starts, and how one that lost an event
    /// recovers: each has the versions that its events carry, so what arrives late is told from what is new.
    /// </summary>
    /// <param name="after">The last one of the page before; none for the first.</param>
    /// <param name="limit">From 1 to <see cref="MaxPage"/>.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<Result<BranchPage>> ListAsync(Guid? after, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Whether a branch is open and takes orders at an instant, with everything counted: whether its business works, its life, what
    /// it offers and its hours. Nobody else works it out. Of an instant that passed it says what the hours of now would give: it does
    /// not remember how the branch was.
    /// </summary>
    /// <param name="branchId">The branch.</param>
    /// <param name="service"><c>eat_in</c>, <c>pickup</c> or <c>delivery</c>.</param>
    /// <param name="at">The instant, up to 24 months before or after now. One that is further is refused.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<Result<OpeningFacts>> GetOpeningAsync(
        Guid branchId,
        string service,
        DateTimeOffset at,
        CancellationToken cancellationToken
    );
}
