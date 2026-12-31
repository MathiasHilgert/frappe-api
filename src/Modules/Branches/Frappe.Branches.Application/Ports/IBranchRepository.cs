using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Application.Ports;

internal interface IBranchRepository
{
    Task<Branch?> GetAsync(BranchId id, CancellationToken cancellationToken);

    /// <summary>
    /// The branch with its row held until the work ends. It is held before its schedule, and after the roster.
    /// </summary>
    Task<Branch?> HoldAsync(BranchId id, CancellationToken cancellationToken);

    /// <summary>
    /// At most <paramref name="take"/> of the ones whose last day is that one or before and that nobody closed yet,
    /// held, the oldest first. One that somebody holds is left for the next time, and <paramref name="but"/> for
    /// whoever asks.
    /// </summary>
    Task<IReadOnlyList<Branch>> HoldEndingAsync(
        DateOnly day,
        BranchId? but,
        int take,
        CancellationToken cancellationToken
    );

    /// <summary>When one that was read was created.</summary>
    DateTimeOffset CreatedAt(Branch branch);

    void Add(Branch branch);

    /// <summary>With everything that is of it.</summary>
    void Remove(Branch branch);
}
