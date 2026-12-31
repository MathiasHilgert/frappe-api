using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Domain.Attention;

internal static class AttentionReasons
{
    /// <summary>How long something goes on before somebody may have forgotten it.</summary>
    public const int LongWhile = 30;

    /// <summary>What a branch needs at an instant.</summary>
    /// <param name="life">Whether it works.</param>
    /// <param name="hasWorked">Whether it ever did.</param>
    /// <param name="createdAt">When it was begun.</param>
    /// <param name="isReached">Whether somebody can call or write to it, there or at its business.</param>
    /// <param name="hasStopsAhead">Whether a food truck still goes somewhere.</param>
    /// <param name="timetable">Everything loaded about its time.</param>
    /// <param name="now">The instant.</param>
    public static IReadOnlyList<AttentionReason> Of(
        BranchLife life,
        bool hasWorked,
        DateTimeOffset createdAt,
        bool isReached,
        bool hasStopsAhead,
        Timetable timetable,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(life);
        ArgumentNullException.ThrowIfNull(timetable);
        var today = timetable.DayOf(now);
        var state = life.StateOn(today);
        if (state is BranchState.InPreparation)
            return !hasWorked && createdAt <= now.AddDays(-LongWhile) ? [AttentionReason.LongInPreparation] : [];

        if (state is not BranchState.InService)
            return [];

        List<AttentionReason> needs = [];
        if (!isReached)
            needs.Add(AttentionReason.NoContact);

        if (timetable.OpensOnlyAtStops && !hasStopsAhead)
            needs.Add(AttentionReason.NoStopsAhead);

        if (ClosedWithoutEndSince(timetable, today) <= today.AddDays(-LongWhile))
            needs.Add(AttentionReason.ClosedWithoutEnd);

        return needs;
    }

    /// <summary>
    /// The first day of a closure with no end that began. One that was said again, with another reason, is of the day that it began: the closed days
    /// right before it are of the same closure.
    /// </summary>
    private static DateOnly? ClosedWithoutEndSince(Timetable timetable, DateOnly today)
    {
        if (
            timetable.Periods.FirstOrDefault(period => period.LastDay is null && period.FirstDay <= today)
            is not { } endless
        )
            return null;

        var since = endless.FirstDay;
        while (
            timetable.Periods.FirstOrDefault(one => one.Hours is null && one.LastDay == since.AddDays(-1)) is { } before
        )
            since = before.FirstDay;

        return since;
    }
}
