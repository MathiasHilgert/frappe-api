using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Domain.Openings;

/// <summary>One day of work of a branch, or of one way of serving, in instants.</summary>
internal sealed class OpenDay
{
    private readonly OpeningLayer _layer;
    private readonly IReadOnlyList<(DateTimeOffset From, DateTimeOffset To)> _shifts;
    private readonly IReadOnlyList<LiveChange> _live;
    private readonly bool _opensOnlyAtStops;

    private OpenDay(
        DateOnly day,
        DateTimeOffset start,
        OpeningLayer layer,
        IReadOnlyList<(DateTimeOffset From, DateTimeOffset To)> shifts,
        IReadOnlyList<LiveChange> live,
        IReadOnlyList<DateTimeOffset> moments,
        bool opensOnlyAtStops
    )
    {
        Day = day;
        Start = start;
        Moments = moments;
        _layer = layer;
        _shifts = shifts;
        _live = live;
        _opensOnlyAtStops = opensOnlyAtStops;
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

        // The one of its own way of serving goes before the one of the whole branch.
        LiveChange[] live =
        [
            .. timetable
                .Live.Where(change => change.Service == service || change.Service is null)
                .Where(change => change.From < end && change.End > start)
                .OrderBy(change => change.Service is null),
        ];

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
        return new(day, start, layer, shifts, live, moments, timetable.OpensOnlyAtStops);

        // An instant is of one day of work only, so what is out of it does not count.
        (DateTimeOffset From, DateTimeOffset To) Clip(Shift shift)
        {
            var zone = timetable.ZoneOf(day);
            var (from, to) = (zone.InstantOf(day, shift.StartMinute), zone.InstantOf(day, shift.EndMinute));
            return (from < start ? start : from, to > end ? end : to);
        }
    }

    /// <summary>Whether it is open at an instant of this day, and which layer says so.</summary>
    public (bool IsOpen, OpeningLayer Layer) At(DateTimeOffset instant)
    {
        if (_live.FirstOrDefault(change => change.IsInForceAt(instant)) is { } live)
        {
            // Without a stop that day there is no place to be open at.
            return live.IsOpen && _opensOnlyAtStops && _shifts.Count == 0
                ? (false, _layer)
                : (live.IsOpen, OpeningLayer.Live);
        }

        return (_shifts.Any(shift => shift.From <= instant && instant < shift.To), _layer);
    }
}
