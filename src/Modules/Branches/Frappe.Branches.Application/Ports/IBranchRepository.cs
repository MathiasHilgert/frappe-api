using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Application.Ports;

internal interface IBranchRepository
{
    Task<Branch?> GetAsync(BranchId id, CancellationToken cancellationToken);

    void Add(Branch branch);

    /// <summary>With everything that is of it.</summary>
    void Remove(Branch branch);
}
