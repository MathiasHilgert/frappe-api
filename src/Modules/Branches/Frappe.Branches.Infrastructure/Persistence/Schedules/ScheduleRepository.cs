using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Schedules;

namespace Frappe.Branches.Infrastructure.Persistence.Schedules;

internal sealed class ScheduleRepository(BranchesDbContext context) : IScheduleRepository
{
    public void Add(Schedule schedule) => context.Schedules.Add(schedule);
}
