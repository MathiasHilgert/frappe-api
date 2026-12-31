using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Rosters;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Branches.Infrastructure.Persistence.Rosters;

internal sealed class RosterRepository(BranchesDbContext context, TimeProvider time) : IRosterRepository
{
    public async Task<int> HoldAsync(RosterId business, CancellationToken cancellationToken)
    {
        // An update that changes nothing holds the row as any other does, also the first time, when it has to be
        // written.
        var now = time.GetUtcNow();
        var limits = await context
            .Database.SqlQuery<int>(
                $"""
                INSERT INTO branches.rosters (id, tenant_id, version, created_at, created_by, modified_at, modified_by)
                VALUES ({business.Value}, {business.Value}, 1, {now}, 'system', {now}, 'system')
                ON CONFLICT (id) DO UPDATE SET id = EXCLUDED.id
                RETURNING coalesce(raised_to, {Roster.Default}) AS "Value"
                """
            )
            .ToListAsync(cancellationToken);
        return limits.Single();
    }

    public async Task<bool> HoldIfThereAsync(RosterId business, CancellationToken cancellationToken)
    {
        var held = await context
            .Database.SqlQuery<Guid>(
                $"""SELECT id AS "Value" FROM branches.rosters WHERE id = {business.Value} FOR NO KEY UPDATE"""
            )
            .ToListAsync(cancellationToken);
        return held.Count > 0;
    }

    public async Task<Roster> GetHeldAsync(RosterId business, CancellationToken cancellationToken)
    {
        await HoldAsync(business, cancellationToken);
        return await context.Rosters.SingleAsync(roster => roster.Id == business, cancellationToken);
    }

    // It runs once the row is held, so it sees what whoever held it before left.
    public Task<int> CountAsync(CancellationToken cancellationToken) =>
        context.Branches.CountAsync(branch => branch.ClosedForGoodAt == null, cancellationToken);
}
