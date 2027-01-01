using Frappe.Branches.Application.Branches;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;

namespace Frappe.Branches.Application.Ports;

/// <summary>Reads the branches of the business of the work, each with its schedule.</summary>
internal interface IBranchReader
{
    Task<StoredBranch?> FindAsync(BranchId id, CancellationToken cancellationToken);

    /// <summary>The same, with what it tells of itself.</summary>
    Task<WholeBranch?> FindWholeAsync(BranchId id, CancellationToken cancellationToken);

    /// <summary>What a branch tells of itself, alone.</summary>
    Task<BranchProfile?> FindProfileAsync(BranchId id, CancellationToken cancellationToken);

    /// <summary>Several, each with its schedule. The ones that are not there are not answered.</summary>
    Task<IReadOnlyList<StoredBranch>> FindAsync(IReadOnlyCollection<BranchId> ids, CancellationToken cancellationToken);

    /// <summary>Every one that is not closed for good, each with its schedule.</summary>
    Task<IReadOnlyList<StoredBranch>> ListWorkingAsync(CancellationToken cancellationToken);

    /// <summary>
    /// At most <paramref name="take"/> of the ones in service after one, by their ids. One whose last day ended is not,
    /// though nobody wrote it down yet.
    /// </summary>
    Task<IReadOnlyList<WholeBranch>> ListInServiceAsync(
        DateTimeOffset now,
        BranchId? after,
        int take,
        CancellationToken cancellationToken
    );

    /// <summary>To look at. Whoever adds one holds the row of the business first, and counts them then.</summary>
    Task<BranchRoom> RoomAsync(CancellationToken cancellationToken);

    /// <summary>A branch alone, for whoever has its schedule already.</summary>
    Task<TypedBranch?> FindBranchAsync(BranchId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<TypedBranch>> FindBranchesAsync(
        IReadOnlyCollection<BranchId> ids,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// At most <paramref name="take"/> of them by name, after the last one of the page before: those that are closed
    /// for good, or the rest.
    /// </summary>
    Task<IReadOnlyList<WholeBranch>> ListAsync(
        bool areClosedForGood,
        DateTimeOffset now,
        BranchId? after,
        int take,
        CancellationToken cancellationToken
    );
}
