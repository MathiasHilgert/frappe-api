using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;

namespace Frappe.Branches.Application.Ports;

internal interface IScheduleRepository
{
    void Add(Schedule schedule);

    /// <summary>
    /// The schedule of a branch that is there, with its row held until the work ends. What holds the row of the branch too
    /// holds that one first.
    /// </summary>
    Task<Schedule> HoldAsync(BranchId branch, CancellationToken cancellationToken);
}
