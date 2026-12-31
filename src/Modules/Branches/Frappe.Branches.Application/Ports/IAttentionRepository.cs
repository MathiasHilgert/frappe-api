using Frappe.Branches.Application.Attention;
using Frappe.Branches.Domain.Attention;
using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Application.Ports;

/// <summary>What was told that the branches of the business of the work need.</summary>
internal interface IAttentionRepository
{
    /// <summary>
    /// The branches that may need something, or that needed it: most of them never do, and are not read.
    /// </summary>
    /// <param name="isReachedByItsBusiness">Whether a branch with no contact of its own is reached all the
    /// same.</param>
    /// <param name="begunBefore">Since when a branch in preparation has been so for long.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    Task<IReadOnlyList<WatchedBranch>> ListWatchedAsync(
        bool isReachedByItsBusiness,
        DateTimeOffset begunBefore,
        CancellationToken cancellationToken
    );

    /// <summary>What was told of some branches, with its rows held.</summary>
    Task<IReadOnlyList<BranchAttention>> HoldAsync(
        IReadOnlyCollection<BranchId> branches,
        CancellationToken cancellationToken
    );

    void Add(BranchAttention attention);
}
