using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Schedules;

/// <summary>
/// Where a food truck goes, and when. It has no list of its own: it changes the stops of its schedule, which is whom
/// everybody asks, and who tells the others.
/// </summary>
/// <param name="stops">The stops of the schedule.</param>
internal sealed class Itinerary(List<Stop> stops)
{
    /// <summary>The ones that it still goes to. One of today that is over is not one of them.</summary>
    public IReadOnlyList<Stop> Ahead(Timetable timetable, DateTimeOffset now)
    {
        var today = timetable.DayOf(now);
        return
        [
            .. stops.Where(stop => stop.NextOn(timetable.IsOver(stop, now) ? today.AddDays(1) : today) is not null),
        ];
    }

    /// <summary>The ones of a day of work or later, the next one first.</summary>
    public IReadOnlyList<Stop> From(DateOnly today) =>
        [
            .. stops
                .Where(stop => stop.NextOn(today) is not null)
                .OrderBy(stop => stop.NextOn(today))
                .ThenBy(stop => stop.Shift.StartMinute),
        ];

    /// <summary>The ones that have days left, each of them cancelled.</summary>
    public IEnumerable<Stop> Cancelled(Timetable timetable, DateTimeOffset now) =>
        stops
            .Where(stop => stop.NextOn(timetable.DayOf(now)) is null && !timetable.IsDone(stop, now))
            .OrderBy(stop => stop.FirstDay)
            .ThenBy(stop => stop.Shift.StartMinute);

    /// <summary>
    /// Loads a stop, or says whole what one with its id is now. Two are never at the same time of a day. One that began
    /// is said with the first day it had, and changes from today on, or from tomorrow when its new hours of today
    /// passed. The days that somebody cancelled stay so while it still goes on them.
    /// </summary>
    /// <param name="stop">The stop.</param>
    /// <param name="timetable">Everything that says when its branch is open.</param>
    /// <param name="now">The instant.</param>
    public Result<ItineraryChange> Load(Stop stop, Timetable timetable, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(stop);
        var today = timetable.DayOf(now);
        var before = stops.Find(one => one.Id == stop.Id);

        if (before is not null && OnlyHides(stop, before, timetable, now))
            return HideWhereItWas(before.Hidden(), before, timetable, now)
                ? ItineraryChange.Places
                : ItineraryChange.None;

        var tonight = LeftForTonight(stop, timetable, now);
        if (stop.IsPublic && (before is { IsPublic: false } || tonight is { IsPublic: false }))
            return StopErrors.ShownApart;

        var isKept = stop.FirstDay == before?.FirstDay;
        if (
            stop.LastDay < today
            || before?.LastDay < today
            || (!isKept && (stop.FirstDay < today || before?.FirstDay < today))
        )
            return StopErrors.Passed;

        var furthest = today.AddMonths(Branch.MonthsAhead);
        if (stop.FirstDay > furthest || stop.LastDay > furthest)
            return TimetableErrors.DateTooFar;

        // Only once it is of a day that somebody may load: the calendar has no day before its first one.
        var accepted = timetable.Accepts(stop);
        if (accepted.IsFailure)
            return accepted.Error;

        var loaded = before is null ? stop : stop.Keeping(before);
        if (loaded.Equals(before))
            return ItineraryChange.None;

        var changed = timetable.Change(tonight ?? before, loaded, now);
        if (changed.IsFailure)
            return changed.Error;

        Stop[] others = [.. stops.Where(one => one.Id != stop.Id && one.Id != tonight?.Id)];
        (var passed, loaded) = changed.Value;
        loaded = AfterToday(before is null ? loaded : loaded.Keeping(before), before, others, timetable, now);
        if (others.Any(one => loaded.Meets(one, today)))
            return StopErrors.Overlaps;

        if (!HasRoomFor(stop, others, timetable, now))
            return StopErrors.TooMany;

        Replace(before, loaded, today);
        Replace(tonight, passed, today);
        if (!loaded.IsPublic)
            HideWhereItWas(loaded, before, timetable, now);

        return ItineraryChange.Route;
    }

    /// <summary>
    /// Nobody else sees the place of a stop any more, nor where it was. It may be a home, so nothing refuses it: one
    /// that was deleted is hidden where it is still written.
    /// </summary>
    /// <param name="id">The stop.</param>
    /// <param name="timetable">Everything that says when its branch is open.</param>
    /// <param name="now">The instant.</param>
    public Result<ItineraryChange> Hide(StopId id, Timetable timetable, DateTimeOffset now)
    {
        if ((stops.Find(stop => stop.Id == id) ?? stops.Find(stop => stop.PartOf == id)) is not { } stop)
            return StopErrors.NotFound;

        return HideWhereItWas(stop.Hidden(), stop, timetable, now) ? ItineraryChange.Places : ItineraryChange.None;
    }

    /// <summary>
    /// Others see the place of a stop that was hidden, from now on. What is written apart of before, or of tonight,
    /// stays hidden.
    /// </summary>
    public Result<ItineraryChange> Publish(StopId id, Timetable timetable, DateTimeOffset now)
    {
        if (stops.Find(stop => stop.Id == id) is not { } stop)
            return StopErrors.NotFound;

        if (stop.IsPublic)
            return ItineraryChange.None;

        if (timetable.IsDone(stop, now))
            return StopErrors.Passed;

        stops[stops.IndexOf(stop)] = stop.Shown();
        return ItineraryChange.Places;
    }

    /// <summary>
    /// It goes there no more. The days that it was there stay written, today too once it left.
    /// </summary>
    public Result<ItineraryChange> Unload(StopId id, Timetable timetable, DateTimeOffset now)
    {
        if (stops.Find(stop => stop.Id == id) is not { } stop)
            return ItineraryChange.None;

        var passed = timetable.PassedOf(stop, now);
        if (passed is not null && passed.LastDay == stop.LastDay)
            return StopErrors.Passed;

        Replace(stop, passed, timetable.DayOf(now));
        return ItineraryChange.Route;
    }

    /// <summary>
    /// It does not go one day of a weekly stop, or goes again. Another one may have been loaded there meanwhile.
    /// </summary>
    public Result<ItineraryChange> Cancel(
        StopId id,
        DateOnly day,
        bool isCancelled,
        Timetable timetable,
        DateTimeOffset now
    )
    {
        if (stops.Find(stop => stop.Id == id) is not { } stop)
            return StopErrors.NotFound;

        var today = timetable.DayOf(now);
        if (stop.Weekday is null || day < today || !stop.WouldGoOn(day))
            return StopErrors.NotOnThatDay;

        if (day == today && timetable.HasLeft(stop, now))
            return StopErrors.Passed;

        if (day > today.AddMonths(Branch.MonthsAhead))
            return TimetableErrors.DateTooFar;

        var changed = stop.Cancelling(day, isCancelled);
        if (changed.Equals(stop))
            return ItineraryChange.None;

        if (!isCancelled && stops.Exists(one => one.Id != id && one.IsOn(day) && changed.Meets(one, day)))
            return StopErrors.Overlaps;

        Replace(stop, changed, today);
        return ItineraryChange.Route;
    }

    /// <summary>It goes nowhere any more: only where it was stays written.</summary>
    public void End(Timetable timetable, DateTimeOffset now)
    {
        Stop[] passed = [.. stops.Select(stop => timetable.PassedOf(stop, now)).OfType<Stop>()];
        stops.Clear();
        stops.AddRange(passed);
    }

    /// <summary>
    /// Whether another of its kind may be loaded. The weekly ones that end today are counted apart: one of them may be what
    /// is left for tonight of one that goes on. What is left for tonight of a single one is not counted, since the one that
    /// was moved is.
    /// </summary>
    private static bool HasRoomFor(Stop stop, Stop[] others, Timetable timetable, DateTimeOffset now)
    {
        var today = timetable.DayOf(now);
        var alike = others.Count(one =>
            (one.Weekday is null) == (stop.Weekday is null)
            && (
                stop.Weekday is null
                    ? one.PartOf is null || one.LastDay > today
                    : (one.LastDay <= today) == (stop.LastDay <= today)
            )
            && !timetable.IsDone(one, now)
        );
        return alike < (stop.Weekday is null ? Schedule.MaxSingleStops : Schedule.MaxWeeklyStops);
    }

    /// <summary>
    /// It was today already and those hours are over, so that is written, and the same stop goes on from tomorrow: it
    /// is no other one that it would meet. It is not taken away from where the truck is now, on a second visit of the
    /// day.
    /// </summary>
    private static Stop AfterToday(Stop loaded, Stop? before, Stop[] others, Timetable timetable, DateTimeOffset now)
    {
        var today = timetable.DayOf(now);
        var isThereAgain = before?.IsOn(today) is true && !timetable.HasLeft(loaded, now);
        return !isThereAgain && others.Any(one => one.Root == loaded.Root && loaded.Meets(one, today))
            ? loaded.StartingOn(today.AddDays(1)) ?? loaded
            : loaded;
    }

    /// <summary>
    /// Whether what is said now only hides it. Whoever finds out that it was a home hides it, also once it is over:
    /// that is all there is to do.
    /// </summary>
    private static bool OnlyHides(Stop said, Stop before, Timetable timetable, DateTimeOffset now) =>
        !(before.LastDay < timetable.DayOf(now)) && said.Keeping(before) == before.Hidden();

    /// <summary>
    /// What is left for tonight of a stop that was moved to another day while the truck was there, when it is said to
    /// be today again: it gives way, as the stop would if nobody had moved it. None when it is not today, or those
    /// hours are over.
    /// </summary>
    private Stop? LeftForTonight(Stop said, Timetable timetable, DateTimeOffset now)
    {
        var today = timetable.DayOf(now);
        return said.IsOn(today)
            ? stops.Find(one => one.PartOf == said.Id && one.IsOn(today) && !timetable.HasLeft(one, now))
            : null;
    }

    /// <summary>
    /// What is written of the same stop goes with it, wherever it was: it may be a home, and it was one then too. So
    /// does another stop that ended there, or ends today. It says whether there was any left to hide.
    /// </summary>
    private bool HideWhereItWas(Stop hidden, Stop? before, Timetable timetable, DateTimeOffset now)
    {
        var today = timetable.DayOf(now);
        var isNews = false;
        for (var index = 0; index < stops.Count; index++)
        {
            var stop = stops[index];
            var isOver = timetable.IsDone(stop, now) || (stop.Weekday is not null && stop.LastDay <= today);
            var isThere = stop.Place == hidden.Place || stop.Place == before?.Place;
            if (!stop.IsPublic || (stop.Root != hidden.Root && !(isThere && isOver)))
                continue;

            stops[index] = stop.Hidden();
            isNews = true;
        }

        return isNews;
    }

    private void Replace(Stop? before, Stop? after, DateOnly today)
    {
        stops.RemoveAll(stop => stop.Id == before?.Id || stop.LastDay < today.AddDays(-Schedule.DaysOfWhatPassed));
        if (after is not null)
            stops.Add(after);
    }
}
