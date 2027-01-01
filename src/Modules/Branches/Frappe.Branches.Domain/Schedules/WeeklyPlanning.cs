using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Schedules;

/// <summary>
/// The normal week of a branch and the one that is about to take its place. It changes nothing: it answers how they
/// would be, and its schedule keeps them and tells the others.
/// </summary>
/// <param name="Hours">The normal week. None until somebody loads it, and for a food truck.</param>
/// <param name="LookedAtWith">The end of the day that the normal week was looked at with.</param>
/// <param name="Next">The normal week from a day to come on. None when nothing changes.</param>
internal sealed record WeeklyPlanning(Hours? Hours, TimeOnly? LookedAtWith, NextHours? Next)
{
    /// <summary>Whether a week may be the one of this branch, which opens on some day while it is in service.</summary>
    public static Result Accepts(
        Hours hours,
        Timetable timetable,
        bool isInService,
        IReadOnlyCollection<Service> offers
    )
    {
        var accepted = timetable.Accepts(hours);
        if (accepted.IsFailure)
            return accepted;

        return isInService && !hours.OpensFor(offers) ? BranchErrors.RequiredInService : Result.Success;
    }

    /// <summary>Whether a week may be the next one of this branch: it begins on a day to come, and not too far.</summary>
    public static Result AcceptsNext(
        NextHours next,
        Timetable timetable,
        DateOnly today,
        bool isInService,
        IReadOnlyCollection<Service> offers
    )
    {
        if (next.From <= today)
            return TimetableErrors.NextHoursNotAhead;

        return next.From > today.AddMonths(Branch.MonthsAhead)
            ? TimetableErrors.DateTooFar
            : Accepts(next.Hours, timetable, isInService, offers);
    }

    /// <summary>The same, once the day of work of the next hours came: they are the normal ones.</summary>
    /// <param name="today">The day of work.</param>
    /// <param name="endsAt">When the day ends. They were looked at each time that it changed.</param>
    public WeeklyPlanning On(DateOnly today, TimeOnly endsAt) =>
        Next is { } next && next.From <= today ? new(next.Hours, endsAt, Next: null) : this;

    /// <summary>
    /// The normal week of a day of work, and the one that is still ahead of it: once their day came the next hours are
    /// the normal ones, though nobody touched them.
    /// </summary>
    public (Hours? Hours, NextHours? Next) HoursOn(DateOnly today) =>
        Next is { } next && next.From <= today ? (next.Hours, null) : (Hours, Next);

    /// <summary>
    /// Whether it opens on some day for one of these ways of serving: with the hours of a day of work, and with the
    /// ones that are still ahead of it.
    /// </summary>
    public bool OpensFor(IReadOnlyCollection<Service> offers, DateOnly today)
    {
        var (hours, next) = HoursOn(today);
        return (hours ?? next?.Hours)?.OpensFor(offers) is true && (next?.Hours ?? hours)!.OpensFor(offers);
    }

    /// <summary>With another normal week from now on, whole.</summary>
    /// <param name="hours">The week, which was accepted.</param>
    /// <param name="timetable">Everything that says when its branch is open, with these weeks.</param>
    /// <param name="today">The day of work.</param>
    public Result<WeeklyPlanning> Plan(Hours hours, Timetable timetable, DateOnly today)
    {
        var endsAt = timetable.LastRule.EndsAt;
        if (hours.Equals(Hours))
            return this with { LookedAtWith = endsAt };

        var loaded = (timetable with { Hours = hours }).StillSaysEveryService(today);
        return loaded.IsFailure ? loaded.Error : this with { Hours = hours, LookedAtWith = endsAt };
    }

    /// <summary>With other next hours, in place of the ones there were.</summary>
    /// <param name="next">The week, which was accepted, and its first day.</param>
    /// <param name="timetable">Everything that says when its branch is open, with these weeks.</param>
    /// <param name="today">The day of work.</param>
    public Result<WeeklyPlanning> PlanNext(NextHours next, Timetable timetable, DateOnly today)
    {
        if (next.Equals(Next))
            return this;

        // Later than the ones there are, the normal week goes on for longer: it comes back as when these are taken
        // away.
        var goesOn = next.From > Next?.From ? AcceptsTheWeekThatComesBack(timetable) : Result.Success;
        if (goesOn.IsFailure)
            return goesOn.Error;

        var loaded = (timetable with { Next = next }).StillSaysEveryService(today);
        return loaded.IsFailure ? loaded.Error : this with { Next = next };
    }

    /// <summary>With no next hours: the normal week goes on as it is.</summary>
    /// <param name="isInService">Whether its branch works, so it keeps hours on some day.</param>
    /// <param name="offers">The ways its branch serves.</param>
    /// <param name="timetable">Everything that says when its branch is open, with these weeks.</param>
    /// <param name="today">The day of work.</param>
    public Result<WeeklyPlanning> UnplanNext(
        bool isInService,
        IReadOnlyCollection<Service> offers,
        Timetable timetable,
        DateOnly today
    )
    {
        if (Next is null)
            return this;

        if (isInService && Hours?.OpensFor(offers) is not true)
            return BranchErrors.RequiredInService;

        var accepted = AcceptsTheWeekThatComesBack(timetable);
        if (accepted.IsFailure)
            return accepted.Error;

        var loaded = (timetable with { Next = null }).StillSaysEveryService(today);
        return loaded.IsFailure ? loaded.Error : this with { Next = null };
    }

    /// <summary>
    /// The normal week goes on for longer than somebody thought, and the day may end at another hour than when it was
    /// looked at: what would be cut then, or be of another day, is named. The rest was looked at when it was loaded,
    /// and does not come back with it.
    /// </summary>
    private Result AcceptsTheWeekThatComesBack(Timetable timetable)
    {
        if (Hours is null)
            return Result.Success;

        var usual = timetable with
        {
            OpensOnlyAtStops = false,
            Next = null,
            Dates = new Dictionary<DateOnly, SpecialDate>(),
            Periods = [],
            Stops = [],
        };
        var last = timetable.LastRule;
        return LookedAtWith is { } before && before != last.EndsAt
            ? (usual with { Rules = [last with { EndsAt = before }] }).Accepts(last)
            : usual.Accepts(Hours);
    }
}
