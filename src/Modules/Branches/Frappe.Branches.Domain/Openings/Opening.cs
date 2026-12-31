using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Domain.Openings;

/// <summary>
/// Whether a branch is open. It is never kept: it follows from what is loaded now and from the instant that is asked.
/// It does not remember: of an instant long ago it says what would be of it with the hours and the life the branch has
/// today.
/// </summary>
internal static class Opening
{
    /// <summary>
    /// How many days are looked at after the last one that anything loaded speaks of. From there on each week is like
    /// the one before, and a second one is there because a change of the clock may skip a shift of the first.
    /// </summary>
    private const int DaysAfterTheLastSaid = 15;

    /// <summary>Whether it is open at an instant, for the branch and for each way of serving.</summary>
    /// <param name="isBusinessActive">Whether the business works now. When it does not, none of its branches
    /// does.</param>
    /// <param name="life">Whether the branch is in service.</param>
    /// <param name="offers">The ways it serves.</param>
    /// <param name="timetable">Everything loaded about its time.</param>
    /// <param name="instant">When it is asked for.</param>
    public static OpeningStatus At(
        bool isBusinessActive,
        BranchLife life,
        IReadOnlySet<Service> offers,
        Timetable timetable,
        DateTimeOffset instant
    )
    {
        ArgumentNullException.ThrowIfNull(life);
        ArgumentNullException.ThrowIfNull(offers);
        ArgumentNullException.ThrowIfNull(timetable);

        var day = timetable.DayOf(instant);
        var services = Enum.GetValues<Service>().ToDictionary(service => service, service => Of(service));
        var branch = Of(service: null);

        if (offers.Count > 0)
            branch = LimitedBy(branch, [.. offers.Select(service => services[service]).Where(one => one.IsOpen)]);

        return new(instant, day, branch, services);

        Openness Of(Service? service)
        {
            if (!isBusinessActive)
                return ClosedBy(OpeningLayer.Business);

            if (!life.ServesOn(day))
                return ClosedBy(OpeningLayer.Life);

            return service is { } one && !offers.Contains(one)
                ? ClosedBy(OpeningLayer.NotOffered)
                : Look(life, timetable, service, day, instant);
        }
    }

    private static Openness ClosedBy(OpeningLayer layer) =>
        new(IsOpen: false, AcceptsOrders: false, layer, OpenUntil: null, OrdersUntil: null, OpensAt: null);

    /// <summary>
    /// Its doors may be open while no way of serving takes orders, or while the last one that does is about to stop: a
    /// branch says no more than the ways of serving that are open.
    /// </summary>
    private static Openness LimitedBy(Openness branch, IReadOnlyList<Openness> open)
    {
        if (!branch.IsOpen)
            return branch;

        if (open.Count == 0)
            return branch with { AcceptsOrders = false, OrdersUntil = null };

        // One that never closes takes them for ever.
        var last = open.Any(one => one.OrdersUntil is null) ? null : open.Max(one => one.OrdersUntil);
        return branch with
        {
            AcceptsOrders = branch.AcceptsOrders && open.Any(one => one.AcceptsOrders),
            OrdersUntil = last is null || branch.OrdersUntil <= last ? branch.OrdersUntil : last,
        };
    }

    private static Openness Look(
        BranchLife life,
        Timetable timetable,
        Service? service,
        DateOnly day,
        DateTimeOffset instant
    )
    {
        var today = OpenDay.Of(timetable, day, service);
        var (isOpen, layer) = today.At(instant);
        var change = NextChange(life, timetable, service, day, instant, isOpen);
        if (!isOpen)
            return ClosedBy(layer) with { OpensAt = change?.At, Reason = today.ReasonAt(instant) };

        DateTimeOffset? ordersUntil = change is { } closing
            ? LastOrderOf(timetable, service, closing.At, closing.LastDay)
            : null;
        return new(
            IsOpen: true,
            AcceptsOrders: !(instant >= ordersUntil),
            layer,
            OpenUntil: change?.At,
            ordersUntil,
            OpensAt: null
        );
    }

    /// <summary>
    /// When the last order of an opening is taken. One that is no longer than that margin takes them until it closes:
    /// whoever opens for so little wants to sell.
    /// </summary>
    private static DateTimeOffset LastOrderOf(Timetable timetable, Service? service, DateTimeOffset end, DateOnly day)
    {
        var margin = TimeSpan.FromMinutes(timetable.LastOrderOf(day, service).Value);
        var open = OpenDay.Of(timetable, day, service);
        var start = open.StartOfWhatEndsAt(end);

        // A shift that starts with the day of work may go on from one of the day before.
        var isShift = start == open.StartOfShiftsThatEndAt(end);
        while (isShift && start == open.Start && end - start <= margin)
        {
            day = day.AddDays(-1);
            open = OpenDay.Of(timetable, day, service);
            if (open.StartOfShiftsThatEndAt(start.Value) is not { } before)
                break;

            start = before;
        }

        return end - start <= margin ? end : end - margin;
    }

    /// <summary>
    /// The first instant after this one that it is not as it is now, and the day of work that ended there.
    /// </summary>
    private static (DateTimeOffset At, DateOnly LastDay)? NextChange(
        BranchLife life,
        Timetable timetable,
        Service? service,
        DateOnly today,
        DateTimeOffset instant,
        bool isOpen
    )
    {
        var last = LastToLookAt(life, timetable, today);
        for (var date = today; date <= last; date = date.AddDays(1))
        {
            // Nothing opens it after its last day, so an opening ends there whatever is loaded.
            if (!life.ServesOn(date))
                return isOpen ? (timetable.BoundsOf(date).Start, date.AddDays(-1)) : null;

            if (IsAllTheSame(timetable, date, service, isOpen))
                continue;

            var day = OpenDay.Of(timetable, date, service);
            foreach (var moment in day.Moments.Where(moment => moment > instant))
            {
                if (day.At(moment).IsOpen != isOpen)
                    return (moment, moment == day.Start ? date.AddDays(-1) : date);
            }
        }

        return null;
    }

    /// <summary>
    /// Whether a day is open, or closed, from its first instant to its last. Most days of a long closure are, and of
    /// what never closes: there are up to two years of them, and nothing to look for inside.
    /// </summary>
    private static bool IsAllTheSame(Timetable timetable, DateOnly date, Service? service, bool isOpen)
    {
        // In no zone is a day more than one ahead of the one of UTC.
        if (timetable.Live.Any(change => date <= DateOnly.FromDateTime(change.End.UtcDateTime).AddDays(1)))
            return false;

        var hours = timetable.HoursOf(date, service).Hours;
        return isOpen ? hours.IsAllDay : hours.IsClosed;
    }

    private static DateOnly LastToLookAt(BranchLife life, Timetable timetable, DateOnly today)
    {
        DateOnly[] said = [today, timetable.LastDaySaid, life.LastDay ?? today];
        return said.Max().AddDays(DaysAfterTheLastSaid);
    }
}
