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
    /// The ones whose last day is that one or before and that nobody closed yet, held, the oldest first, and without
    /// <paramref name="but"/>. They are all of them, or one that is left out would keep its name: a business never has more
    /// than its roster allows.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="but">One that is left out, if any.</param>
    /// <param name="waits">Whether one that somebody holds is waited for. If not, it is left for the next time.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    Task<IReadOnlyList<Branch>> HoldEndingAsync(
        DateOnly day,
        BranchId? but,
        bool waits,
        CancellationToken cancellationToken
    );

    /// <summary>When one that was read was created.</summary>
    DateTimeOffset CreatedAt(Branch branch);

    void Add(Branch branch);

    /// <summary>With everything that is of it.</summary>
    void Remove(Branch branch);
}
