using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Holidays.Events;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Domain.Holidays;

/// <summary>
/// The holidays of one place in one year, and where they come from. It belongs to no business: only the holiday job
/// changes it, and each holiday added, moved or removed is told to every module.
/// </summary>
internal sealed class HolidayCalendar : AggregateRoot<HolidayCalendarId>
{
    // More than this many future holidays gone at once is more likely a broken source than a decree.
    private const int MostRemovedAtOnce = 2;

    private readonly List<Holiday> _holidays = [];

    private HolidayCalendar(HolidayCalendarId id, CountryCode country, DivisionCode? division, int year)
        : base(id)
    {
        Country = country;
        Division = division;
        Place = division?.Value ?? country.Value;
        Year = year;
        Source = string.Empty;
    }

    public CountryCode Country { get; }

    public DivisionCode? Division { get; }

    /// <summary>The code of the place: the division's, or the country's for a national calendar.</summary>
    [Auditable]
    public string Place { get; }

    public int Year { get; }

    public CalendarStatus Status { get; private set; }

    /// <summary>
    /// No rule and no correction names the place any more, so it answers as one with no calendar. The row stays:
    /// if the place comes back, its versions go on from where they were.
    /// </summary>
    public bool IsRetired { get; private set; }

    [Auditable]
    public string Source { get; private set; }

    [Auditable]
    public string? SourceVersion { get; private set; }

    /// <summary>When the job last compared it with its sources, whether or not anything changed.</summary>
    [NotAudited("It moves every day, and says only that the job ran.")]
    public DateTimeOffset CheckedAt { get; private set; }

    /// <summary>
    /// When the official source last answered, with a file or with none. A calendar that is new, or that came back,
    /// counts from that day, so a source that never answers is noticed too.
    /// </summary>
    [NotAudited("It moves every day, and says only that the source answered.")]
    public DateTimeOffset? SourceAnsweredAt { get; private set; }

    public IReadOnlyList<Holiday> Holidays => _holidays;

    public static HolidayCalendar Open(CountryCode country, DivisionCode? division, int year) =>
        new(HolidayCalendarId.Of(country, division, year), country, division, year);

    public void SourceAnswered(DateTimeOffset at) => SourceAnsweredAt = at;

    /// <summary>
    /// Brings the calendar to what its sources say now. An official file that touches a day already past, or that
    /// takes more than two future days away, changes nothing and fails, unless a person accepted that version of it.
    /// The rules and the corrections are reviewed files of the repository: what they change is taken.
    /// </summary>
    public Result Refresh(CalendarEdition edition, DateOnly today, DateTimeOffset checkedAt)
    {
        ArgumentNullException.ThrowIfNull(edition);
        var next = edition.Holidays.ToDictionary(holiday => holiday.Key, StringComparer.Ordinal);
        var removed = _holidays.Where(holiday => !next.ContainsKey(holiday.Key)).ToList();
        var stored = _holidays.ToDictionary(holiday => holiday.Key, StringComparer.Ordinal);
        var isGuarded = edition.SourceVersion is not null && !edition.IsAccepted && _holidays.Count > 0;
        if (isGuarded && Suspicion(stored, next, removed, today) is { } reason)
            return HolidayErrors.SuspiciousChange(Id, reason, edition.SourceVersion);

        IsRetired = false;
        var wasOfficial = Status != CalendarStatus.Provisional;
        Status = edition.Status;
        Source = edition.Source;
        SourceVersion = edition.SourceVersion;
        CheckedAt = checkedAt;
        var isOfficial = edition.Status != CalendarStatus.Provisional;
        foreach (var holiday in removed)
        {
            _holidays.Remove(holiday);
            var official = wasOfficial && !holiday.IsProvisional;
            Raise(new HolidayRemoved(Id, Country, Division, holiday.Key, holiday.Date, holiday.Category, official));
        }

        foreach (
            var draft in edition
                .Holidays.OrderBy(draft => draft.Date)
                .ThenBy(draft => draft.Key, StringComparer.Ordinal)
        )
            Take(draft, stored.GetValueOrDefault(draft.Key), isOfficial && !draft.IsProvisional);

        return Result.Success;
    }

    /// <summary>Closes the calendar: it loses its holidays, and each one is announced as removed.</summary>
    public Result Retire(DateOnly today, DateTimeOffset checkedAt)
    {
        var taken = Refresh(CalendarEdition.Retired, today, checkedAt);
        IsRetired = taken.IsSuccess;
        return taken;
    }

    private static string? Suspicion(
        Dictionary<string, Holiday> stored,
        Dictionary<string, HolidayDraft> next,
        List<Holiday> removed,
        DateOnly today
    )
    {
        var touchesThePast =
            removed.Any(holiday => holiday.Date < today)
            || next.Values.Any(draft =>
                stored.TryGetValue(draft.Key, out var holiday)
                    ? (holiday.Date != draft.Date && (holiday.Date < today || draft.Date < today))
                        // The category says whether the day was off: one already past keeps the one it had.
                        || (
                            holiday.Date < today
                            && !string.Equals(holiday.Category, draft.Category, StringComparison.Ordinal)
                        )
                    : draft.Date < today
            );
        if (touchesThePast)
            return "a day already past would change.";

        var futureRemoved = removed.Count(holiday => holiday.Date >= today);
        return futureRemoved > MostRemovedAtOnce ? $"{futureRemoved} future holidays would be removed at once." : null;
    }

    private void Take(HolidayDraft draft, Holiday? holiday, bool isOfficial)
    {
        if (holiday is null)
        {
            _holidays.Add(Holiday.Of(Id, draft));
            Raise(new HolidayAdded(Id, Country, Division, draft.Key, draft.Date, draft.Category, isOfficial));
            return;
        }

        var previous = holiday.Date;
        holiday.Take(draft);
        if (previous != draft.Date)
            Raise(new HolidayMoved(Id, Country, Division, draft.Key, draft.Date, previous, draft.Category, isOfficial));
    }
}
