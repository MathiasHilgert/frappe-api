using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Ports;
using Frappe.Geo.Contracts;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Holidays;

/// <summary>The holidays that a branch was asked for, and that somebody still has to answer.</summary>
internal sealed class PendingHolidays(IHolidayQuestions questions, IGeoFacade geo, TimeProvider time)
{
    /// <summary>
    /// The next one first. A day that was loaded meanwhile waits for nobody. Geo is asked for their names only when
    /// there is any.
    /// </summary>
    public async ValueTask<Result<IReadOnlyList<ShownPendingHoliday>>> OfAsync(
        StoredBranch stored,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(stored);
        var timetable = stored.Schedule.AsTimetable(stored.HasStops);
        var today = timetable.DayOf(time.GetUtcNow());
        var unanswered = await questions.ListUnansweredAsync(stored.Branch.Id, today, cancellationToken);
        var waiting = unanswered
            .Where(holiday => holiday.WaitsFor(timetable, stored.Branch.Life))
            .OrderBy(holiday => holiday.Day)
            .ThenBy(holiday => holiday.Calendar, StringComparer.Ordinal)
            .ThenBy(holiday => holiday.Key, StringComparer.Ordinal)
            .ToList();
        if (waiting.Count == 0)
            return Result.Of<IReadOnlyList<ShownPendingHoliday>>([]);

        var kept = await geo.ListHolidaysOfCalendarsAsync(
            [.. waiting.Select(holiday => holiday.Calendar).Distinct(StringComparer.Ordinal)],
            waiting[0].Day,
            waiting[^1].Day,
            cancellationToken
        );
        if (kept.IsFailure)
            return kept.Error;

        // One that moved a moment ago is not that day any more: the next run of the job asks for the new one.
        return Result.Of<IReadOnlyList<ShownPendingHoliday>>([
            .. from holiday in waiting
            join known in kept.Value on holiday equals KeptHolidays.Of(known)
            select new ShownPendingHoliday(holiday.Calendar, holiday.Key, holiday.Day, known.Name),
        ]);
    }
}
