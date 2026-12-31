using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Application.Ports;

internal interface IBranchRepository
{
    Task<Branch?> GetAsync(BranchId id, CancellationToken cancellationToken);

    /// <summary>The branch with its row held until the work ends. It is held before its schedule, and after the roster.</summary>
    Task<Branch?> HoldAsync(BranchId id, CancellationToken cancellationToken);

    /// <summary>When one that was read was created.</summary>
    DateTimeOffset CreatedAt(Branch branch);

    void Add(Branch branch);

    /// <summary>With everything that is of it.</summary>
    void Remove(Branch branch);
}
