using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>A part of the day with a name, with the names it is sent with.</summary>
/// <param name="Moment">Its code in <c>/v1/branch-options</c>.</param>
/// <param name="Days">The days of the week it is on.</param>
/// <param name="Hours">
/// When it is. What starts before the hour its day of work ends is of its night: 01:00 of a Friday is the one from Friday to
/// Saturday.
/// </param>
internal sealed record ShownMoment(string Moment, IReadOnlyList<Weekday> Days, ShownShift Hours)
{
    public static ShownMoment Of(Moment moment)
    {
        ArgumentNullException.ThrowIfNull(moment);
        return new(moment.Code.Value, [.. moment.Days.Select(Weekdays.Of)], ShownShift.Of(moment.Shift));
    }
}
