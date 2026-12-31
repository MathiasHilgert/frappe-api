using Frappe.Branches.Domain.Openings;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Schedules;

/// <summary>
/// What somebody changed at the moment: the pauses and the extra openings of a branch. It has no list of its own: it
/// changes the ones of its schedule, which is whom everybody asks, and who tells the others.
/// </summary>
/// <param name="live">The changes of the schedule.</param>
internal sealed class LiveLog(List<LiveChange> live)
{
    private const int DaysOfAnEndedChange = 2;

    /// <summary>
    /// The ones that count at an instant, the first one first. The clock of another server may be a little ahead: what
    /// somebody did there before this is done.
    /// </summary>
    public IReadOnlyList<LiveChange> InForceAt(DateTimeOffset now)
    {
        var latest = live.Select(change => change.EndedAt ?? change.From).Append(now).Max();
        return [.. live.Where(change => change.IsInForceAt(latest)).OrderBy(change => change.From)];
    }

    /// <summary>
    /// Pauses the branch, or one way it serves, or opens it outside its hours. It ends by itself with the day of work
    /// at the latest, and takes the place of the one of the same scope that was in force. A pause only stops what was
    /// opened, which goes on after it if it had time left.
    /// </summary>
    /// <param name="change">What is changed, since now.</param>
    /// <param name="timetable">Everything that says when its branch is open. A food truck is never open without a
    /// place.</param>
    /// <param name="now">The instant.</param>
    /// <returns>The change as it was kept.</returns>
    public Result<LiveChange> Change(LiveChange change, Timetable timetable, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Until <= now)
            return TimetableErrors.LiveEndPassed;

        if (change.Until > timetable.BoundsOf(timetable.DayOf(now)).End)
            return TimetableErrors.LiveTooLate;

        // The last thing that was done wins, and the clock of another server may be a little ahead: it begins after all
        // there is.
        if (live.Count > 0 && live.Max(before => before.From) is var last && last >= change.From)
            change = change with { From = last.AddMicroseconds(1) };

        // The one it takes the place of is no place to be at any more.
        var left = Ended(live, IsReplaced, now);
        if (timetable.OpensOnlyAtStops && change.IsOpen && !MakesAStopLonger(change, left, timetable))
            return StopErrors.NeedsAPlace;

        EndWhere(IsReplaced, now);
        live.RemoveAll(before => before.End < now.AddDays(-DaysOfAnEndedChange));
        live.Add(change);
        return change;

        bool IsReplaced(LiveChange before) => before.Service == change.Service && (change.IsOpen || !before.IsOpen);
    }

    /// <summary>
    /// Ends the ones of these that go on. It says whether there was any. One that somebody began while this one waited
    /// for its turn may begin after now: it ends where it begins.
    /// </summary>
    public bool EndWhere(Predicate<LiveChange> isIt, DateTimeOffset now)
    {
        var after = Ended(live, isIt, now);
        if (after.SequenceEqual(live))
            return false;

        for (var index = 0; index < after.Count; index++)
            live[index] = after[index];

        return true;
    }

    /// <summary>
    /// The openings of a food truck that make no stop longer any more, since the stop is gone or its day is closed:
    /// they open nothing, so they end, and nobody is told that they go on.
    /// </summary>
    public void EndOpeningsWithNoStop(Timetable timetable, DateTimeOffset now)
    {
        if (!timetable.OpensOnlyAtStops)
            return;

        // What pauses them says nothing of where the truck is.
        var opened = timetable with { Live = [.. live.Where(change => change.IsOpen)] };
        var today = opened.DayOf(now);
        EndWhere(change => change.IsOpen && !IsAtAStop(change), now);

        bool IsAtAStop(LiveChange opening) =>
            OpenDay.Of(opened, today, opening.Service).At(opening.From > now ? opening.From : now)
                is (true, OpeningLayer.Live);
    }

    /// <summary>The same changes, with the ones of these that go on ended now.</summary>
    private static List<LiveChange> Ended(
        IEnumerable<LiveChange> live,
        Predicate<LiveChange> isIt,
        DateTimeOffset now
    ) =>
        [
            .. live.Select(change =>
                change.End <= now || change.End <= change.From || !isIt(change)
                    ? change
                    : change with
                    {
                        EndedAt = change.From > now ? change.From : now,
                    }
            ),
        ];

    /// <summary>
    /// A food truck is never open without a place, so an opening that touches no stop would open nothing.
    /// </summary>
    private static bool MakesAStopLonger(LiveChange opening, IEnumerable<LiveChange> left, Timetable timetable)
    {
        var after = timetable with { Live = [.. left, opening] };
        var today = OpenDay.Of(after, after.DayOf(opening.From), opening.Service);
        return today.At(opening.From) is (true, OpeningLayer.Live);
    }
}
