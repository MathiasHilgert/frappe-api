using Frappe.Geo.Application.Ports;
using Frappe.Geo.Domain.Holidays;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Holidays.RefreshHolidays;

/// <summary>
/// Reads each official file with no unit of work open, then saves each calendar in a short one of its own. A calendar
/// that fails keeps what it had and does not stop the others; the run fails afterwards, so the job alerts.
/// </summary>
[ExternalEffect]
internal sealed class RefreshHolidaysHandler(
    IUnitOfWorkScope unitOfWork,
    IHolidayBooks books,
    IOfficialHolidays officialFiles,
    CalendarRefresher refresher
) : ICommandHandler<RefreshHolidays, Result>
{
    /// <summary>This year and the next two.</summary>
    public const int Years = 3;

    /// <summary>More than one calendar was held in one run; the message says each one.</summary>
    public const string SeveralHeldCode = "geo.holidays.several_held";

    public async ValueTask<Result> Handle(RefreshHolidays command, CancellationToken cancellationToken)
    {
        List<Error> failures = [];
        foreach (var book in await books.ReadAsync(cancellationToken))
        {
            var first = book.Today(command.At).Year;
            var kept = Enumerable
                .Range(first, Years)
                .SelectMany(year => book.PlacesIn(year).Select(place => (Place: place, Year: year)))
                .ToList();
            foreach (var (place, year) in kept)
            {
                // Only a country has an official file; a division's holidays are its rules.
                var fetch = place is null
                    ? await officialFiles.GetAsync(book.Country, year, cancellationToken)
                    : OfficialFetch.NoSource;
                if (fetch.Outcome == OfficialFetchOutcome.Unreadable)
                {
                    failures.Add(OfficialReading.Unreadable(fetch.Source!, version: null, fetch.Problem!));
                    continue;
                }

                var saved = await unitOfWork.RunAsync(
                    token => refresher.RefreshAsync(book, place, year, fetch, command.At, token),
                    writesInbox: false,
                    cancellationToken
                );
                if (saved.IsFailure)
                    failures.Add(saved.Error);
                else if (saved.Value.SourceSilentSince is { } since)
                    failures.Add(HolidayErrors.SourceSilent(HolidayCalendarId.Of(book.Country, place, year), since));
            }

            var retired = await RetireAsync(book, first, command.At, cancellationToken);
            if (retired is { IsSuccess: true, Value: > 0 })
                retired = await RetireAsync(book, first, command.At, cancellationToken);

            if (retired.IsFailure)
                failures.Add(retired.Error);
        }

        // Every calendar that was held is named: the message is what tells a person which version to accept.
        return failures.Count switch
        {
            0 => Result.Success,
            1 => failures[0],
            _ => Error.Conflict(SeveralHeldCode, string.Join(' ', failures.Select(failure => failure.Message))),
        };
    }

    private ValueTask<Result<int>> RetireAsync(
        HolidayBook book,
        int year,
        DateTimeOffset at,
        CancellationToken cancellationToken
    ) =>
        unitOfWork.RunAsync(
            token => refresher.RetireAsync(book, year, at, token),
            writesInbox: false,
            cancellationToken
        );
}
