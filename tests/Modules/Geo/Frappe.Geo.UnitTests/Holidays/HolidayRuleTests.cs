using Frappe.Geo.Domain.Holidays;

namespace Frappe.Geo.UnitTests.Holidays;

public sealed class HolidayRuleTests
{
    [Test]
    [Arguments(2025, "2025-06-16")]
    [Arguments(2026, "2026-06-15")]
    [Arguments(2027, "2027-06-21")]
    [Arguments(2022, "2022-06-20")]
    [Arguments(2023, "2023-06-17")]
    [Arguments(2029, "2029-06-17")]
    [Arguments(2028, "2028-06-17")]
    public async Task MovableHoliday_GoesToTheMondayTheLawSays_AndRemembersItsDay(int year, string expected)
    {
        var draft = HolidayFixtures.Flag.In(year, isProvisional: true).Single();

        var kept = DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture);
        await Assert.That(draft.Date).IsEqualTo(kept);
        await Assert.That(draft.OriginalDate).IsEqualTo(kept.Day == 17 ? (DateOnly?)null : new DateOnly(year, 6, 17));
        await Assert.That(draft.IsProvisional).IsTrue();
        await Assert.That(draft.Key).IsEqualTo("flag");
    }

    [Test]
    public async Task SecondDayOfARuleInOneYear_HasAKeyOfItsOwn()
    {
        var rule = HolidayFixtures.NewYear with { Date = new(RuleDateKind.Islamic, 1, 1, 0, DayOfWeek.Sunday, 0) };

        var drafts = rule.In(2008, isProvisional: false).ToList();

        await Assert.That(drafts.Select(draft => draft.Key)).IsEquivalentTo(["new-year", "new-year-2"]);
        await Assert.That(drafts.All(draft => draft.OriginalDate is null)).IsTrue();
    }

    [Test]
    [Arguments(2028, 28, 27, "Tuesday back to Monday")]
    [Arguments(2029, 28, 30, "Wednesday on to Friday")]
    [Arguments(2030, 28, 29, "Thursday on to Friday")]
    [Arguments(2031, 28, 28, "Friday stays")]
    [Arguments(2027, 28, 28, "Sunday stays")]
    public async Task ToMondayOrFriday_MovesOnlyTheMiddleOfTheWeek(int year, int day, int kept, string why)
    {
        var rule = HolidayFixtures.Christmas with
        {
            Date = HolidayFixtures.Fixed(11, day),
            Move = MoveRule.ToMondayOrFriday,
        };

        var holiday = rule.In(year, isProvisional: false).Single();

        await Assert.That(holiday.Date).IsEqualTo(new DateOnly(year, 11, kept)).Because(why);
        await Assert.That(holiday.OriginalDate is null).IsEqualTo(day == kept);
    }

    [Test]
    [Arguments(2026, 26, "Saturday back to Friday")]
    [Arguments(2027, 28, "Sunday on to Monday")]
    [Arguments(2028, 27, "Tuesday stays")]
    [Arguments(2025, 27, "Friday stays")]
    [Arguments(2022, 27, "Monday stays")]
    public async Task OffWeekend_MovesOnlyASaturdayOrASunday(int year, int kept, string why)
    {
        var rule = HolidayFixtures.Christmas with { Date = HolidayFixtures.Fixed(6, 27), Move = MoveRule.OffWeekend };

        var holiday = rule.In(year, isProvisional: false).Single();

        await Assert.That(holiday.Date).IsEqualTo(new DateOnly(year, 6, kept)).Because(why);
    }
}
