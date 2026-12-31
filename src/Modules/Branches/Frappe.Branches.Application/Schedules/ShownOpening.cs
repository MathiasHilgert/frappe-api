using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Domain.Openings;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>Whether a branch is open, and each way of serving.</summary>
/// <param name="BusinessDay">The day of work it is. The small hours are of the day before.</param>
/// <param name="Branch">Its doors.</param>
/// <param name="Services">Each way of serving, which may have hours of its own.</param>
/// <param name="StopId">
/// The stop where a food truck is, or where it opens next: one of <c>schedule.stops</c>. None for the rest, and with
/// none ahead.
/// </param>
/// <param name="Moments">Breakfast, lunch and the rest on that day of work, cut to its hours. They open
/// nothing.</param>
/// <param name="Holiday">A holiday of that day of work that nobody said anything of: its hours are not
/// confirmed.</param>
internal sealed record ShownOpening(
    DateOnly BusinessDay,
    ShownOpenness Branch,
    ShownServicesOpenness Services,
    Guid? StopId,
    IReadOnlyList<ShownMomentOfADay> Moments,
    ShownPendingHoliday? Holiday
)
{
    /// <summary>It is never kept: it follows from what is loaded and from the instant.</summary>
    public static ShownOpening At(
        StoredBranch stored,
        bool isBusinessActive,
        DateTimeOffset instant,
        IReadOnlyList<ShownPendingHoliday> pending
    )
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(pending);
        var timetable = stored.Schedule.AsTimetable(stored.HasStops);
        var status = Opening.At(
            isBusinessActive,
            stored.Branch.Life,
            stored.Branch.Offers.ToHashSet(),
            timetable,
            instant
        );
        return new(
            status.BusinessDay,
            Show(status.Branch),
            ShownServicesOpenness.Of(one => Show(status.Services[one])),
            WhereItIs()?.Id.Value,
            MomentsOfTheDay(),
            pending.FirstOrDefault(holiday => holiday.Date == status.BusinessDay)
        );

        IReadOnlyList<ShownMomentOfADay> MomentsOfTheDay() =>
            [
                .. timetable
                    .MomentsOf(status.BusinessDay)
                    .Select(one => new ShownMomentOfADay(one.Code.Value, There(one.From), There(one.To))),
            ];

        DateTimeOffset There(DateTimeOffset at) => timetable.ThereAt(at);

        // One way of serving may go on at a stop where the rest is over.
        Stop? WhereItIs()
        {
            // One that was a food truck keeps the stops where it was, and is at none.
            if (!stored.HasStops)
                return null;

            Openness[] all = [status.Branch, .. status.Services.Values];
            var open = all.Any(one => one.IsOpen) ? instant : all.Min(one => one.OpensAt);
            return open is { } at ? timetable.StopAt(at) : null;
        }

        ShownOpenness Show(Openness openness) => ShownOpenness.Of(openness, timetable.ThereAt);
    }
}
