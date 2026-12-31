using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Domain.Openings;

/// <summary>One day of work of a branch, or of one way of serving, in instants.</summary>
internal sealed class OpenDay
{
    private readonly OpeningLayer _layer;
    private readonly IReadOnlyList<(DateTimeOffset From, DateTimeOffset To)> _shifts;
    private readonly IReadOnlyList<LiveChange> _live;
    private readonly ClosingReasonCode? _reason;

    private OpenDay(
        DateOnly day,
        DateTimeOffset start,
        OpeningLayer layer,
        IReadOnlyList<(DateTimeOffset From, DateTimeOffset To)> shifts,
        IReadOnlyList<LiveChange> live,
        IReadOnlyList<DateTimeOffset> moments,
        ClosingReasonCode? reason
    )
    {
        Day = day;
        Start = start;
        Moments = moments;
        _layer = layer;
        _shifts = shifts;
        _live = live;
        _reason = reason;
    }

    public DateOnly Day { get; }

    public DateTimeOffset Start { get; }

    /// <summary>The instants of the day at which something may change, in order.</summary>
    public IReadOnlyList<DateTimeOffset> Moments { get; }

    public static OpenDay Of(Timetable timetable, DateOnly day, Service? service)
    {
        var (start, end) = timetable.BoundsOf(day);
        var (layer, hours) = timetable.HoursOf(day, service);
        (DateTimeOffset From, DateTimeOffset To)[] shifts = hours.IsAllDay
            ? [(start, end)]
            : [.. hours.Shifts.Select(Clip).Where(shift => shift.From < shift.To)];

        // The last thing somebody did wins: whoever pauses everything stops also what was opened on its own before. Of two that
        // were done at once, the one of its own way of serving.
        LiveChange[] live =
        [
            .. timetable
                .Live.Where(change => change.Service == service || change.Service is null)
                .Where(change => change.From < end && change.End > start)
                .OrderByDescending(change => change.From)
                .ThenBy(change => change.Service is null),
        ];
        if (timetable.OpensOnlyAtStops)
            live = [.. live.Except(AwayFrom(shifts, live))];

        DateTimeOffset[] moments =
        [
            .. shifts
                .SelectMany(shift => new[] { shift.From, shift.To })
                .Concat(live.SelectMany(change => new[] { change.From, change.End }))
                .Append(start)
                .Where(moment => start <= moment && moment < end)
                .Distinct()
                .Order(),
        ];
        return new(day, start, layer, shifts, live, moments, timetable.Dates.GetValueOrDefault(day)?.Reason);

        // An instant is of one day of work only, so what is out of it does not count.
        (DateTimeOffset From, DateTimeOffset To) Clip(Shift shift)
        {
            var zone = timetable.ZoneOf(day);
            var (from, to) = (zone.InstantOf(day, shift.StartMinute), zone.InstantOf(day, shift.EndMinute));
            return (from < start ? start : from, to > end ? end : to);
        }
    }

    /// <summary>Whether it is open at an instant of this day, and which layer says so.</summary>
    public (bool IsOpen, OpeningLayer Layer) At(DateTimeOffset instant) =>
        _live.FirstOrDefault(change => change.IsInForceAt(instant)) is { } live
            ? (live.IsOpen, OpeningLayer.Live)
            : (_shifts.Any(shift => shift.From <= instant && instant < shift.To), _layer);

    /// <summary>Why it is closed at an instant of this day, when somebody said it.</summary>
    public ClosingReasonCode? ReasonAt(DateTimeOffset instant) =>
        _live.FirstOrDefault(change => change.IsInForceAt(instant)) is { } live ? live.Reason : _reason;

    /// <summary>
    /// Since when it was going to be open until an instant of this day, or until its end: as it was loaded, so what a pause leaves
    /// of a shift is still that shift. None when what closes it then is no end of anything.
    /// </summary>
    public DateTimeOffset? StartOfWhatEndsAt(DateTimeOffset end)
    {
        var last = end.AddTicks(-1);
        if (_live.FirstOrDefault(change => change.IsInForceAt(last)) is { } live)
            return live.IsOpen && live.End == end ? live.From : null;

        return StartOfShiftsThatEndAt(end);
    }

    /// <summary>The same of its shifts alone: two that touch are one.</summary>
    public DateTimeOffset? StartOfShiftsThatEndAt(DateTimeOffset end)
    {
        DateTimeOffset? start = null;
        for (var to = end; _shifts.Any(shift => shift.To == to); to = start.Value)
            start = _shifts.First(shift => shift.To == to).From;

        return start;
    }

    /// <summary>
    /// The openings of a food truck that make no stop longer: they touch none, nor another opening that does. There is no
    /// place to be open at.
    /// </summary>
    private static List<LiveChange> AwayFrom(
        IEnumerable<(DateTimeOffset From, DateTimeOffset To)> stops,
        IEnumerable<LiveChange> live
    )
    {
        List<(DateTimeOffset From, DateTimeOffset To)> places = [.. stops];
        var away = live.Where(change => change.IsOpen).ToList();
        while (away.FindIndex(Touches) is >= 0 and var next)
        {
            places.Add((away[next].From, away[next].End));
            away.RemoveAt(next);
        }

        return away;

        bool Touches(LiveChange opening) =>
            places.Exists(place => opening.From <= place.To && place.From <= opening.End);
    }
}
