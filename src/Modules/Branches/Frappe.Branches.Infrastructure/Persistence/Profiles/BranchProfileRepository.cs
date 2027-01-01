using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Branches.Infrastructure.Persistence.Profiles;

internal sealed class BranchProfileRepository(BranchesDbContext context) : IBranchProfileRepository
{
    public void Add(BranchProfile profile) => context.Profiles.Add(profile);

    public Task<BranchProfile?> HoldAsync(BranchId branch, CancellationToken cancellationToken) =>
        context
            .Profiles.FromSql($"SELECT * FROM branches.branch_profiles WHERE id = {branch.Value} FOR NO KEY UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
}
