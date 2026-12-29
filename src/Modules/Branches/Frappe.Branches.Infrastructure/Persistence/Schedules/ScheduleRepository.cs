using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Branches.Infrastructure.Persistence.Schedules;

internal sealed class ScheduleRepository(BranchesDbContext context) : IScheduleRepository
{
    public void Add(Schedule schedule) => context.Schedules.Add(schedule);

    public async Task<Schedule?> HoldAsync(BranchId branch, CancellationToken cancellationToken)
    {
        // Its parts are read after it is held, so they are the ones that whoever held it before left.
        await context
            .Database.SqlQuery<Guid>(
                $"""SELECT id AS "Value" FROM branches.schedules WHERE id = {branch.Value} FOR UPDATE"""
            )
            .ToListAsync(cancellationToken);
        return await context
            .Schedules.AsSplitQuery()
            .SingleOrDefaultAsync(schedule => schedule.Id == branch, cancellationToken);
    }

    public async Task<IReadOnlyList<Schedule>> HoldAsync(
        IReadOnlyCollection<BranchId> branches,
        CancellationToken cancellationToken
    )
    {
        Guid[] ids = [.. branches.Select(branch => branch.Value)];
        await context
            .Database.SqlQuery<Guid>(
                $"""SELECT id AS "Value" FROM branches.schedules WHERE id = ANY ({ids}) ORDER BY id FOR UPDATE"""
            )
            .ToListAsync(cancellationToken);
        return await context
            .Schedules.AsSplitQuery()
            .Where(schedule => branches.Contains(schedule.Id))
            .ToListAsync(cancellationToken);
    }
}
