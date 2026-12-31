using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>The seven days, also the ones it is closed.</summary>
internal sealed record ShownWeek(
    ShownDay Monday,
    ShownDay Tuesday,
    ShownDay Wednesday,
    ShownDay Thursday,
    ShownDay Friday,
    ShownDay Saturday,
    ShownDay Sunday
)
{
    public static ShownWeek Of(Week week)
    {
        ArgumentNullException.ThrowIfNull(week);
        return new(
            ShownDay.Of(week[DayOfWeek.Monday]),
            ShownDay.Of(week[DayOfWeek.Tuesday]),
            ShownDay.Of(week[DayOfWeek.Wednesday]),
            ShownDay.Of(week[DayOfWeek.Thursday]),
            ShownDay.Of(week[DayOfWeek.Friday]),
            ShownDay.Of(week[DayOfWeek.Saturday]),
            ShownDay.Of(week[DayOfWeek.Sunday])
        );
    }
}
