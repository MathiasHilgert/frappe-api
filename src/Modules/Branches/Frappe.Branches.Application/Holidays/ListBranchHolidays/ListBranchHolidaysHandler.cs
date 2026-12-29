using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Geo.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Holidays.ListBranchHolidays;

internal sealed class ListBranchHolidaysHandler(
    IBranchReader branches,
    IHolidayQuestions questions,
    HolidaysOfPlaces places,
    TimeProvider time
) : IQueryHandler<ListBranchHolidays, Result<BranchHolidaysResponse>>
{
    public async ValueTask<Result<BranchHolidaysResponse>> Handle(
        ListBranchHolidays query,
        CancellationToken cancellationToken
    )
    {
        var working = await branches.ListWorkingAsync(cancellationToken);
        var now = time.GetUtcNow();
        var today =
            working.Count == 0
                ? DateOnly.FromDateTime(now.UtcDateTime)
                : working.Min(stored => stored.Schedule.AsTimetable(stored.HasStops).DayOf(now));
        var furthest = HolidaysOfPlaces.LastOfTheYear(today);
        var last = query.Until ?? furthest;
        if (last < today || last > furthest)
            return BranchErrors.Together(("until", HolidayErrors.Until))!;

        var kept = await places.OfAsync(working.Select(stored => stored.Branch), today, last, cancellationToken);
        if (kept.IsFailure)
            return kept.Error;

        // The one of last year is at most some weeks away from the same day: those of the moon go back eleven days a year.
        var said = await questions.ListAsync(today.AddYears(-1).AddDays(-40), last, cancellationToken);
        var holidays =
            from stored in working
            from holiday in kept.Value.In(stored.Branch.Locality)
            group stored.Branch by holiday into those
            select Show(those.Key, those, said);
        return new BranchHolidaysResponse(
            [
                .. holidays
                    .OrderBy(holiday => holiday.Date)
                    .ThenBy(holiday => holiday.Calendar, StringComparer.Ordinal)
                    .ThenBy(holiday => holiday.Key, StringComparer.Ordinal),
            ],
            kept.Value.Missing
        );
    }

    private static BranchHolidaysResponse.BranchHoliday Show(
        GeoKeptHoliday known,
        IEnumerable<Branch> branches,
        IReadOnlyList<HolidayQuestion> said
    )
    {
        var holiday = KeptHolidays.Of(known);
        var asked = said.FirstOrDefault(question => question.Holiday == holiday);
        List<HolidayQuestion> before =
        [
            .. said.Where(question => question.Holiday.Name == holiday.Name && question.Day.Year < holiday.Day.Year)
                .OrderByDescending(question => question.Day),
        ];
        return new(
            holiday.Calendar,
            holiday.Key,
            holiday.Day,
            known.Name,
            known.IsDayOff,
            known.IsCommercial,
            KeptHolidays.IsAsked(known),
            [
                .. branches.Select(branch => new BranchHolidaysResponse.BranchOnAHoliday(
                    branch.Id.Value,
                    asked?.AnswerOf(branch.Id),
                    before.Select(question => question.AnswerOf(branch.Id)).FirstOrDefault(answer => answer is not null)
                )),
            ]
        );
    }
}
