using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;

namespace Frappe.Geo.Domain.Holidays;

/// <summary>Everything the reviewed files say about the holidays of one country.</summary>
/// <param name="Country">The country.</param>
/// <param name="TimeZone">The time zone its days are counted in: the country's default one.</param>
/// <param name="Rules">Its holidays, as rules.</param>
/// <param name="OfficialTypes">
/// The category each type of line of the official file stands for. The file speaks for those categories: it replaces
/// the rules in them.
/// </param>
/// <param name="Reviewed">Corrections to single holidays.</param>
/// <param name="Accepted">Versions of the official file accepted by hand.</param>
internal sealed record HolidayBook(
    CountryCode Country,
    string TimeZone,
    IReadOnlyList<HolidayRule> Rules,
    IReadOnlyDictionary<string, string> OfficialTypes,
    IReadOnlyList<ReviewedHoliday> Reviewed,
    IReadOnlyList<AcceptedVersion> Accepted
)
{
    /// <summary>
    /// The places that keep a calendar of a year: the country, as none, and then each division a rule is a holiday
    /// of or a correction of that year names. A division none of them names has no calendar, and is told apart from
    /// one with no holidays.
    /// </summary>
    public IReadOnlyList<DivisionCode?> PlacesIn(int year) =>
        [
            null,
            .. Rules
                .Select(rule => rule.Division)
                .Concat(Reviewed.Where(correction => correction.Year == year).Select(correction => correction.Division))
                .Where(division => division is not null)
                .Distinct()
                .OrderBy(division => division!.Value.Value, StringComparer.Ordinal),
        ];

    /// <summary>The day it is in the country at that instant: a holiday is past when its day ended there.</summary>
    public DateOnly Today(DateTimeOffset at) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, TimeZoneInfo.FindSystemTimeZoneById(TimeZone)).DateTime);

    /// <summary>Whether the official file speaks for a category.</summary>
    public bool IsOfficial(string category) => OfficialTypes.Values.Contains(category, StringComparer.Ordinal);
}
