using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>Where a food truck goes, and when.</summary>
/// <param name="Id">What names it in its route.</param>
/// <param name="Date">Its day, for one that goes once.</param>
/// <param name="Repeats">Its day of every week, for one that goes each.</param>
/// <param name="Hours">Its hours, of the day it starts.</param>
/// <param name="IsPublic">Whether others see its place. When they do not, they see its hours and its city.</param>
/// <param name="Place">Where it is.</param>
internal sealed record ShownStop(
    Guid Id,
    DateOnly? Date,
    ShownRepetition? Repeats,
    ShownShift Hours,
    bool IsPublic,
    ShownStopPlace Place
)
{
    /// <summary>What whoever loads the stops is shown of one.</summary>
    /// <param name="stop">The stop.</param>
    /// <param name="today">The day of work it is: what passed is not shown.</param>
    /// <param name="names">What its city is called, by its code.</param>
    public static ShownStop Of(Stop stop, DateOnly today, IReadOnlyDictionary<string, string> names)
    {
        ArgumentNullException.ThrowIfNull(stop);
        ArgumentNullException.ThrowIfNull(names);
        IReadOnlyList<DateOnly> cancelled = [.. stop.Cancelled.Where(day => day >= today)];
        var repeats = stop.Weekday is { } weekday
            ? new ShownRepetition(Weekdays.Of(weekday), stop.FirstDay, stop.LastDay, cancelled)
            : null;
        var city = stop.Locality.Value;
        return new(
            stop.Id.Value,
            repeats is null ? stop.FirstDay : null,
            repeats,
            ShownShift.Of(stop.Shift),
            stop.IsPublic,
            new(
                stop.Place.Name,
                stop.Place.Street,
                new(city, names[city]),
                stop.Place.Point is { } point ? new(point.Latitude, point.Longitude) : null
            )
        );
    }
}
