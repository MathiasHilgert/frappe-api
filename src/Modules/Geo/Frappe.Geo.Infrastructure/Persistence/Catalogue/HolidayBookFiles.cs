using Frappe.Geo.Application.Ports;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Holidays;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>The holiday files of every country, read from the same reviewed files as the rest of the catalogue.</summary>
internal sealed class HolidayBookFiles(CatalogueReader reader) : IHolidayBooks
{
    public async Task<IReadOnlyList<HolidayBook>> ReadAsync(CancellationToken cancellationToken)
    {
        var content = await reader.ReadAsync(cancellationToken);
        return
        [
            .. content
                .Holidays.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => Book(pair.Key, content.Countries[pair.Key].TimeZones[0], pair.Value)),
        ];
    }

    private static HolidayBook Book(string code, string timeZone, HolidaysFile file) =>
        new(
            new CountryCode(code),
            timeZone,
            [.. file.Rules.Select(rule => Rule(file, rule))],
            file.OfficialTypes,
            [.. (file.Reviewed ?? []).Select(Reviewed)],
            [.. (file.Accepted ?? []).Select(accepted => new AcceptedVersion(accepted.Year, accepted.Version))]
        );

    private static HolidayRule Rule(HolidaysFile file, HolidayRuleFile rule) =>
        new(
            rule.Key,
            Text(rule.Name),
            rule.Category,
            rule.Community,
            rule.Community is { } community ? Text(file.Communities[community]) : null,
            Date(rule.Date),
            rule.Move is null ? MoveRule.None : HolidayRules.Moves[rule.Move],
            rule.Matches ?? [],
            rule.Division is null ? null : new DivisionCode(rule.Division)
        );

    private static RuleDate Date(RuleDateFile date) =>
        new(
            date.Kind switch
            {
                "fixed" => RuleDateKind.Fixed,
                "nth-weekday" => RuleDateKind.NthWeekday,
                "easter" => RuleDateKind.Easter,
                "hebrew" => RuleDateKind.Hebrew,
                _ => RuleDateKind.Islamic,
            },
            date.Month,
            date.Day,
            date.Week,
            date.Weekday is null ? DayOfWeek.Sunday : Enum.Parse<DayOfWeek>(date.Weekday, ignoreCase: true),
            date.Offset
        );

    private static ReviewedHoliday Reviewed(ReviewedHolidayFile correction) =>
        new(
            correction.Year,
            correction.Key,
            correction.Date,
            correction.Name is null ? null : Text(correction.Name),
            correction.Category,
            correction.Division is null ? null : new DivisionCode(correction.Division)
        );

    private static LocalizedText Text(Dictionary<string, string> name) => LocalizedText.Create(name).Value;
}
