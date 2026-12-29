using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>When something is open on a day.</summary>
/// <param name="Kind">Whether it is closed, open all day, or open by shifts.</param>
/// <param name="Shifts">In order, when it is by shifts. None otherwise.</param>
internal sealed record ShownDay(DayKind Kind, IReadOnlyList<ShownShift> Shifts)
{
    public static ShownDay Of(DayHours hours)
    {
        ArgumentNullException.ThrowIfNull(hours);
        var kind = hours switch
        {
            { IsAllDay: true } => DayKind.AllDay,
            { IsClosed: true } => DayKind.Closed,
            _ => DayKind.Shifts,
        };
        return new(kind, [.. hours.Shifts.Select(ShownShift.Of)]);
    }
}
