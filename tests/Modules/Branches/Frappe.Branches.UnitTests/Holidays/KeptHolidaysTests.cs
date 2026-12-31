using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Domain.Places;
using Frappe.Geo.Contracts;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Holidays;

/// <summary>
/// What is known of the holidays of two cities, from 10 May 2027 to 9 May 2028. The calendar of Salta has nothing left.
/// </summary>
public sealed class KeptHolidaysTests
{
    private static readonly LocalityCode BuenosAiresCity = LocalityCode.Create("AR-02000010").Value;
    private static readonly LocalityCode SaltaCity = LocalityCode.Create("AR-66028050").Value;

    private static readonly KeptHolidays Kept = new(
        new(
            [
                One("AR", "christmas", "2027-12-25"),
                One("AR", "labour-day", "2028-05-01"),
                One("AR-02", "foundation", "2027-06-11"),
            ],
            [new("AR-02000010", ["AR", "AR-02"]), new("AR-66028050", ["AR", "AR-66"])],
            [new("AR", 2027), new("AR", 2028), new("AR-02", 2027), new("AR-66", 2027)]
        ),
        Date("2027-05-10"),
        Date("2028-05-09")
    );

    [Test]
    public async Task City_HasTheOnesOfItsCountry_AndItsOwn()
    {
        await Assert.That(Keys(BuenosAiresCity)).IsEqualTo("christmas labour-day foundation");
        await Assert.That(Keys(SaltaCity)).IsEqualTo("christmas labour-day");
        await Assert.That(Keys(LocalityCode.Create("AR-14014010").Value)).IsEqualTo(string.Empty);
        await Assert.That(Kept.IsKept(new("AR-02", "foundation", Date("2027-06-11")), BuenosAiresCity)).IsTrue();
        await Assert.That(Kept.IsKept(new("AR-02", "foundation", Date("2027-06-11")), SaltaCity)).IsFalse();
        await Assert.That(Kept.IsKept(new("AR-02", "foundation", Date("2027-06-12")))).IsFalse();
        await Assert.That(string.Join(' ', Kept.Missing)).IsEqualTo("AR-02/2028 AR-66/2028");
    }

    /// <summary>
    /// Nobody says that a holiday moved when they did not look at its day, or do not have its calendar.
    /// </summary>
    [Test]
    [Arguments("AR", "2027-05-10", true)]
    [Arguments("AR", "2028-05-09", true)]
    [Arguments("AR", "2027-05-09", false)]
    [Arguments("AR", "2028-05-10", false)]
    [Arguments("AR-66", "2027-08-01", true)]
    [Arguments("AR-66", "2028-02-20", false)]
    [Arguments("AR-50", "2027-08-01", false)]
    public async Task Holiday_IsJudged_OnlyWhereItsDayWasLookedAt(string calendar, string day, bool isKnown) =>
        await Assert.That(Kept.Knows(new(calendar, "patron", Date(day)))).IsEqualTo(isKnown);

    /// <summary>The one of next year is another one, and not the day that this one moved to.</summary>
    [Test]
    public async Task OtherDay_IsOfTheSameYear()
    {
        await Assert.That(Kept.OtherDayOf(new("AR", "labour-day", Date("2027-05-12")))).IsNull();
        await Assert.That(Kept.OtherDayOf(new("AR", "christmas", Date("2027-12-24")))).IsEqualTo(Date("2027-12-25"));
        await Assert.That(Kept.OtherDayOf(new("AR-66", "christmas", Date("2027-12-24")))).IsNull();
    }

    [Test]
    [Arguments(true, false, null, true)]
    [Arguments(false, true, null, true)]
    [Arguments(false, false, null, false)]
    [Arguments(true, false, "jewish", false)]
    public async Task DaysOff_AndTheOnesThatPeopleBuy_AreAsked(
        bool isDayOff,
        bool isCommercial,
        string? community,
        bool isAsked
    )
    {
        GeoKeptHoliday holiday = new("AR", "any", Date("2027-08-01"), "Any", isDayOff, isCommercial, community);

        await Assert.That(KeptHolidays.IsAsked(holiday)).IsEqualTo(isAsked);
    }

    private static GeoKeptHoliday One(string calendar, string key, string date) =>
        new(calendar, key, Date(date), key, IsDayOff: true, IsCommercial: false, Community: null);

    private static string Keys(LocalityCode city) => string.Join(' ', Kept.In(city).Select(holiday => holiday.Key));
}
