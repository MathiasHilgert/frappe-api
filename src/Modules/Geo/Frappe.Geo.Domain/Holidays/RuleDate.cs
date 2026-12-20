using System.Globalization;

namespace Frappe.Geo.Domain.Holidays;

/// <summary>When a holiday falls, as a rule. A rule of a lunar calendar may fall twice in one year, or not at all.</summary>
/// <param name="Kind">The kind of rule.</param>
/// <param name="Month">The month, in the calendar of the kind.</param>
/// <param name="Day">The day of the month; unused for a weekday rule.</param>
/// <param name="Week">Which weekday of the month: 1 for the first, -1 for the last.</param>
/// <param name="Weekday">The weekday of a weekday rule.</param>
/// <param name="Offset">Days from Easter Sunday.</param>
internal sealed record RuleDate(RuleDateKind Kind, int Month, int Day, int Week, DayOfWeek Weekday, int Offset)
{
    private const int CommonYearAdar = 6;
    private const int HebrewYearsBefore = 3760;

    private static readonly HebrewCalendar Hebrew = new();
    private static readonly UmAlQuraCalendar Islamic = new();

    public IReadOnlyList<DateOnly> In(int year) =>
        Kind switch
        {
            RuleDateKind.Fixed => Month == 2 && Day == 29 && !DateTime.IsLeapYear(year)
                ? []
                : [new DateOnly(year, Month, Day)],
            RuleDateKind.NthWeekday => [NthWeekdayIn(year)],
            RuleDateKind.Easter => [EasterSunday.Of(year).AddDays(Offset)],
            RuleDateKind.Hebrew => Covers(Hebrew, year) ? HebrewIn(year) : [],
            RuleDateKind.Islamic => Covers(Islamic, year) ? IslamicIn(year) : [],
            _ => throw new InvalidOperationException($"The rule kind {Kind} has no dates."),
        };

    // A lunar calendar is tabulated for some centuries only. Outside them the rule gives no day, and the official file
    // is the only source of that holiday.
    private static bool Covers(Calendar calendar, int year) =>
        year > calendar.MinSupportedDateTime.Year && year < calendar.MaxSupportedDateTime.Year;

    private DateOnly NthWeekdayIn(int year)
    {
        if (Week > 0)
        {
            var first = new DateOnly(year, Month, 1);
            var toWeekday = ((int)Weekday - (int)first.DayOfWeek + 7) % 7;
            return first.AddDays(toWeekday + (7 * (Week - 1)));
        }

        var last = new DateOnly(year, Month, DateTime.DaysInMonth(year, Month));
        var back = ((int)last.DayOfWeek - (int)Weekday + 7) % 7;
        return last.AddDays(-back - (7 * (-Week - 1)));
    }

    private List<DateOnly> HebrewIn(int year)
    {
        List<DateOnly> dates = [];
        foreach (var hebrewYear in new[] { year + HebrewYearsBefore, year + HebrewYearsBefore + 1 })
        {
            // A leap year inserts a second Adar, so every month from Adar on is one further.
            var month =
                Month >= CommonYearAdar && Hebrew.IsLeapYear(hebrewYear, HebrewCalendar.HebrewEra) ? Month + 1 : Month;
            if (Day > Hebrew.GetDaysInMonth(hebrewYear, month, HebrewCalendar.HebrewEra))
                continue;

            var date = DateOnly.FromDateTime(Hebrew.ToDateTime(hebrewYear, month, Day, 0, 0, 0, 0));
            if (date.Year == year)
                dates.Add(date);
        }

        return dates;
    }

    private List<DateOnly> IslamicIn(int year)
    {
        List<DateOnly> dates = [];
        // An islamic year is eleven days shorter, so one gregorian year touches two or three of them.
        var first = Islamic.GetYear(new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Unspecified));
        var last = Islamic.GetYear(new DateTime(year, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));
        for (var islamicYear = first; islamicYear <= last; islamicYear++)
        {
            if (Day > Islamic.GetDaysInMonth(islamicYear, Month))
                continue;

            var date = DateOnly.FromDateTime(Islamic.ToDateTime(islamicYear, Month, Day, 0, 0, 0, 0));
            if (date.Year == year)
                dates.Add(date);
        }

        return dates;
    }
}
