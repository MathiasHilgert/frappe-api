using Frappe.Branches.Application.Branches;
using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Application.Ports;

/// <summary>Reads the branches of the business of the work, each with its schedule.</summary>
internal interface IBranchReader
{
    Task<StoredBranch?> FindAsync(BranchId id, CancellationToken cancellationToken);

    /// <summary>A branch alone, for whoever has its schedule already.</summary>
    Task<TypedBranch?> FindBranchAsync(BranchId id, CancellationToken cancellationToken);

    /// <summary>
    /// At most <paramref name="take"/> of them by name, after the last one of the page before: those that are closed for good,
    /// or the rest.
    /// </summary>
    Task<IReadOnlyList<StoredBranch>> ListAsync(
        bool areClosedForGood,
        BranchId? after,
        int take,
        CancellationToken cancellationToken
    );
}
