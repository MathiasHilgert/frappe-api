using System.Globalization;
using Frappe.Geo.Domain.Holidays;

namespace Frappe.Geo.UnitTests.Holidays;

public sealed class RuleDateTests
{
    [Test]
    public async Task FixedDay_FallsOnItsDay_AndTheTwentyNinthOfFebruary_OnlyInALeapYear()
    {
        await Assert.That(HolidayFixtures.Fixed(7, 9).In(2027)).IsEquivalentTo([new DateOnly(2027, 7, 9)]);
        await Assert.That(HolidayFixtures.Fixed(2, 29).In(2027)).IsEmpty();
        await Assert.That(HolidayFixtures.Fixed(2, 29).In(2028)).IsEquivalentTo([new DateOnly(2028, 2, 29)]);
    }

    [Test]
    [Arguments(10, 3, DayOfWeek.Sunday, 2026, "2026-10-18")]
    [Arguments(6, 3, DayOfWeek.Sunday, 2026, "2026-06-21")]
    [Arguments(5, 1, DayOfWeek.Friday, 2026, "2026-05-01")]
    [Arguments(5, -1, DayOfWeek.Monday, 2026, "2026-05-25")]
    [Arguments(8, -1, DayOfWeek.Monday, 2027, "2027-08-30")]
    [Arguments(2, -2, DayOfWeek.Saturday, 2027, "2027-02-20")]
    public async Task NthWeekday_CountsFromTheStartOrFromTheEnd(
        int month,
        int week,
        DayOfWeek weekday,
        int year,
        string expected
    ) =>
        await Assert
            .That(new RuleDate(RuleDateKind.NthWeekday, month, 0, week, weekday, 0).In(year))
            .IsEquivalentTo([DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture)]);

    [Test]
    [Arguments(-48, "2026-02-16")]
    [Arguments(-2, "2026-04-03")]
    [Arguments(0, "2026-04-05")]
    [Arguments(60, "2026-06-04")]
    public async Task DaysFromEaster_CountBothWays(int offset, string expected) =>
        await Assert
            .That(new RuleDate(RuleDateKind.Easter, 0, 0, 0, DayOfWeek.Sunday, offset).In(2026))
            .IsEquivalentTo([DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture)]);

    [Test]
    [Arguments(1, 1, 2026, "2026-09-12")]
    [Arguments(1, 10, 2026, "2026-09-21")]
    [Arguments(7, 15, 2026, "2026-04-02")]
    [Arguments(7, 22, 2026, "2026-04-09")]
    [Arguments(7, 15, 2027, "2027-04-22")]
    [Arguments(6, 14, 2027, "2027-03-23")]
    [Arguments(6, 14, 2026, "2026-03-03")]
    public async Task HebrewDay_FallsWhereTheMinistrySaysIt_ALeapYearShiftingTheMonthsAfterAdar(
        int month,
        int day,
        int year,
        string expected
    ) =>
        await Assert
            .That(new RuleDate(RuleDateKind.Hebrew, month, day, 0, DayOfWeek.Sunday, 0).In(year))
            .IsEquivalentTo([DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture)]);

    [Test]
    public async Task HebrewDay_ThatAMonthDoesNotHave_FallsNowhere() =>
        await Assert.That(new RuleDate(RuleDateKind.Hebrew, 4, 30, 0, DayOfWeek.Sunday, 0).In(2026)).IsEmpty();

    [Test]
    [Arguments(10, 1, "2026-03-20")]
    [Arguments(12, 10, "2026-05-27")]
    public async Task IslamicDay_FallsWhereTheMinistrySaysIt(int month, int day, string expected) =>
        await Assert
            .That(new RuleDate(RuleDateKind.Islamic, month, day, 0, DayOfWeek.Sunday, 0).In(2026))
            .IsEquivalentTo([DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture)]);

    [Test]
    public async Task IslamicDay_CanFallTwiceInOneYear()
    {
        var dates = new RuleDate(RuleDateKind.Islamic, 1, 1, 0, DayOfWeek.Sunday, 0).In(2008);

        await Assert.That(dates.Count).IsEqualTo(2);
        await Assert.That(dates.All(date => date.Year == 2008)).IsTrue();
    }

    [Test]
    public async Task IslamicDay_ThatAMonthDoesNotHave_IsSkipped()
    {
        // A month of 29 days late in the islamic year 1447, which ends in June 2026; its next turn is in 2027.
        UmAlQuraCalendar calendar = new();
        var month = Enumerable.Range(8, 5).First(late => calendar.GetDaysInMonth(1447, late) == 29);

        await Assert.That(new RuleDate(RuleDateKind.Islamic, month, 30, 0, DayOfWeek.Sunday, 0).In(2026)).IsEmpty();
        await Assert
            .That(new RuleDate(RuleDateKind.Islamic, month, 29, 0, DayOfWeek.Sunday, 0).In(2026).Count)
            .IsEqualTo(1);
    }

    [Test]
    [Arguments(true, 2077)]
    [Arguments(true, 2150)]
    [Arguments(true, 1900)]
    [Arguments(false, 2239)]
    [Arguments(false, 1583)]
    public async Task LunarDay_OfAYearItsCalendarDoesNotCover_FallsNowhere(bool isIslamic, int year) =>
        await Assert
            .That(
                new RuleDate(isIslamic ? RuleDateKind.Islamic : RuleDateKind.Hebrew, 1, 1, 0, DayOfWeek.Sunday, 0).In(
                    year
                )
            )
            .IsEmpty();

    [Test]
    public async Task LunarDay_OfTheLastYearItsCalendarCovers_StillFalls() =>
        await Assert.That(new RuleDate(RuleDateKind.Islamic, 1, 1, 0, DayOfWeek.Sunday, 0).In(2076).Count).IsEqualTo(1);
}
