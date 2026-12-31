using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;

namespace Frappe.Branches.Application.Schedules;

/// <summary>A schedule that is about to change, with what its rules ask of its branch.</summary>
/// <param name="Schedule">The schedule, with its row held.</param>
/// <param name="HasStops">Whether it is of a food truck.</param>
/// <param name="Branch">Its branch, to look at.</param>
internal sealed record HeldSchedule(Schedule Schedule, bool HasStops, Branch Branch)
{
    /// <summary>Whether its branch works, so it keeps hours on some day.</summary>
    public bool IsInService => Branch.Life.State is BranchState.InService;

    /// <summary>Its branch, as the rules of the schedule ask for it.</summary>
    public ScheduledBranch Scheduled => new() { HasStops = HasStops, IsInService = IsInService };
}
