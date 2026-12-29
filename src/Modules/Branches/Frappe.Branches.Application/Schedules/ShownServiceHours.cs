using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>What a way of serving has of its own. None is the one of the branch.</summary>
/// <param name="Week">Its own week.</param>
/// <param name="LastOrderMinutes">How many minutes before it closes it takes the last order.</param>
internal sealed record ShownServiceHours(ShownWeek? Week, int? LastOrderMinutes)
{
    public static ShownServiceHours Of(ServiceHours hours)
    {
        ArgumentNullException.ThrowIfNull(hours);
        return new(hours.Week is null ? null : ShownWeek.Of(hours.Week), hours.LastOrder?.Value);
    }
}
