using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules;

/// <summary>
/// The moments of the day that somebody may load. What nobody chooses any more stays with whoever had it.
/// </summary>
internal sealed class DayMoments(IBranchOptions options)
{
    /// <summary>What is wrong with the moments of some hours; nothing when they have none.</summary>
    /// <param name="hours">The hours that somebody sends.</param>
    /// <param name="schedule">What there is.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public async ValueTask<Error?> RefusalOfAsync(Hours hours, Schedule schedule, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(hours);
        ArgumentNullException.ThrowIfNull(schedule);
        IReadOnlyList<Moment> there = [.. schedule.Hours?.Moments ?? [], .. schedule.NextHours?.Moments ?? []];
        MomentCode[] added =
        [
            .. hours.Moments.Select(moment => moment.Code).Except(there.Select(moment => moment.Code)),
        ];
        if (added.Length == 0)
            return null;

        var offered = await options.OfferedAsync(added, cancellationToken);
        return added.All(offered.Contains) ? null : BranchErrors.Together(("moments", MomentCode.Unknown));
    }
}
