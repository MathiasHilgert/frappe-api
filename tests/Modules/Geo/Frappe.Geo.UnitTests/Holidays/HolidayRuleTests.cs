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
}
