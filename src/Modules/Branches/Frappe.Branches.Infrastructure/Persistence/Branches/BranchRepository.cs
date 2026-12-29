using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Branches.Infrastructure.Persistence.Branches;

internal sealed class BranchRepository(BranchesDbContext context) : IBranchRepository
{
    public Task<Branch?> GetAsync(BranchId id, CancellationToken cancellationToken) =>
        context.Branches.FirstOrDefaultAsync(branch => branch.Id == id, cancellationToken);

    public Task<Branch?> HoldAsync(BranchId id, CancellationToken cancellationToken) =>
        context
            .Branches.FromSql($"SELECT * FROM branches.branches WHERE id = {id.Value} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Branch>> HoldEndingAsync(
        DateOnly day,
        int take,
        CancellationToken cancellationToken
    ) =>
        await context
            .Branches.FromSql(
                $"""
                SELECT * FROM branches.branches
                WHERE last_day <= {day} AND closed_for_good_at IS NULL
                ORDER BY last_day, id LIMIT {take} FOR UPDATE SKIP LOCKED
                """
            )
            .ToListAsync(cancellationToken);

    public DateTimeOffset CreatedAt(Branch branch) =>
        context.Entry(branch).Property<DateTimeOffset>("CreatedAt").CurrentValue;

    public void Add(Branch branch) => context.Branches.Add(branch);

    // What hangs from it goes with it: the database deletes its schedule.
    public void Remove(Branch branch) => context.Branches.Remove(branch);
}
