using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Schedules;

/// <summary>A part of the day with a name, inside the hours of the branch. It informs, and opens nothing.</summary>
/// <param name="Moment">A code of <c>/v1/branch-options</c>, such as <c>lunch</c>.</param>
/// <param name="Days">The days of the week it is on. The same moment may have other hours on other days.</param>
/// <param name="Hours">
/// When it is. What starts before the hour its day of work ends is of its night: 01:00 of a Friday is the one from
/// Friday to Saturday.
/// </param>
internal sealed record MomentRequest(
    [property: MapsTo<MomentCode>] string Moment,
    IReadOnlyList<Weekday> Days,
    ShiftRequest Hours
)
{
    public Result<Moment> Read()
    {
        var v = new RequestValidator();
        var code = v.Field("moment", MomentCode.Create(Moment));
        var days = v.Field("days", ReadDays());
        var shift = v.Field("hours", Shift.Read(Hours?.From, Hours?.To));
        return v.Build(() => Domain.Timetables.Moment.Create(code, days, shift).Value);
    }

    /// <summary>Two days written at once are none of them.</summary>
    private Result<IReadOnlyCollection<DayOfWeek>> ReadDays()
    {
        List<DayOfWeek> days = [.. (Days ?? []).Take(Week.Days.Count + 1).Select(Weekdays.Read).OfType<DayOfWeek>()];
        return days.Count > 0 && days.Count == Days!.Count ? days : TimetableErrors.MomentWithNoDays;
    }
}
