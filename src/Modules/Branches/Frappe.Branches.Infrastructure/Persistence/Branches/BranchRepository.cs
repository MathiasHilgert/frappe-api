using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Branches.Infrastructure.Persistence.Branches;

internal sealed class BranchRepository(BranchesDbContext context) : IBranchRepository
{
    public Task<Branch?> GetAsync(BranchId id, CancellationToken cancellationToken) =>
        context.Branches.FirstOrDefaultAsync(branch => branch.Id == id, cancellationToken);

    public void Add(Branch branch) => context.Branches.Add(branch);

    // What hangs from it goes with it: the database deletes its schedule.
    public void Remove(Branch branch) => context.Branches.Remove(branch);
}
