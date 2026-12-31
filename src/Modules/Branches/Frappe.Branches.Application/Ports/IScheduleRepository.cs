using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;

namespace Frappe.Branches.Application.Ports;

internal interface IScheduleRepository
{
    void Add(Schedule schedule);

    /// <summary>
    /// The schedule of a branch, with its row held until the work ends; none when there is no such branch. What holds
    /// the row of the branch too holds that one first.
    /// </summary>
    Task<Schedule?> HoldAsync(BranchId branch, CancellationToken cancellationToken);

    /// <summary>
    /// The same for several, held in the order of their ids. The ones that are not there are not answered.
    /// </summary>
    Task<IReadOnlyList<Schedule>> HoldAsync(
        IReadOnlyCollection<BranchId> branches,
        CancellationToken cancellationToken
    );
}
