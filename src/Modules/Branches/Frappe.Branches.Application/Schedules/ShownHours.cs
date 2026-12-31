using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>When a branch is open in a normal week, with the names it is sent with.</summary>
/// <param name="Week">The hours of the branch.</param>
/// <param name="LastOrderMinutes">How many minutes before it closes it takes the last order.</param>
/// <param name="Services">What each way of serving has of its own.</param>
/// <param name="Moments">Breakfast, lunch and the rest, inside the hours of the branch.</param>
internal sealed record ShownHours(
    ShownWeek Week,
    int LastOrderMinutes,
    ShownServicesHours Services,
    IReadOnlyList<ShownMoment> Moments
)
{
    public static ShownHours? Of(Hours? hours)
    {
        if (hours is null)
            return null;

        return new(
            ShownWeek.Of(hours.Week),
            hours.LastOrder.Value,
            ShownServicesHours.Of(hours.Services),
            [.. hours.Moments.Select(ShownMoment.Of)]
        );
    }
}
