using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Stops;

/// <summary>Where a food truck may stop.</summary>
internal sealed class StopPlaces(BranchPlaces places)
{
    /// <summary>
    /// A city of its country with the point near it, where the clocks say the same as in the one of the food truck: it has one
    /// clock, and an hour of a stop is of that one.
    /// </summary>
    /// <returns>The city, with its name.</returns>
    public async ValueTask<Result<NamedLocality>> AcceptAsync(
        Branch branch,
        Schedule schedule,
        Stop stop,
        bool confirmsDistance,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(stop);
        var reaches = schedule.Reaches(stop.FirstDay, now);
        if (reaches.IsFailure)
            return reaches.Error;

        var place = await places.PutAsync(branch, stop.Place.Point, stop.Locality, confirmsDistance, cancellationToken);
        if (place.IsFailure)
            return place.Error;

        // The next time it goes: one that began may have done it for years.
        var today = schedule.AsTimetable(hasStops: true).DayOf(now);
        var day = stop.FirstDay > today ? stop.FirstDay : today;
        var starts = schedule.Zone.InstantOf(day, stop.Shift.StartMinute);
        return place.Value.Zone.ClockAt(starts) == schedule.Zone.ClockAt(starts)
            ? place.Value.Locality
            : StopErrors.OtherClock;
    }

    /// <summary>The same, and loads it.</summary>
    public async ValueTask<Result<NamedLocality>> LoadAsync(
        HeldSchedule held,
        Stop stop,
        bool confirmsDistance,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(held);
        if (!held.HasStops)
            return StopErrors.NotAFoodTruck;

        var city = await AcceptAsync(held.Branch, held.Schedule, stop, confirmsDistance, now, cancellationToken);
        if (city.IsFailure)
            return city;

        var loaded = held.Schedule.Load(stop, held.HasStops, held.IsInService, now);
        return loaded.IsFailure ? loaded.Error : city;
    }
}
