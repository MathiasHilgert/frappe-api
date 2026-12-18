using Frappe.Geo.Domain.Holidays;

namespace Frappe.Geo.UnitTests.Holidays;

public sealed class EasterSundayTests
{
    [Test]
    [Arguments(2000, 4, 23)]
    [Arguments(2008, 3, 23)]
    [Arguments(2024, 3, 31)]
    [Arguments(2025, 4, 20)]
    [Arguments(2026, 4, 5)]
    [Arguments(2027, 3, 28)]
    [Arguments(2038, 4, 25)]
    [Arguments(2285, 3, 22)]
    public async Task Easter_FallsOnTheSundayTheChurchesKeep(int year, int month, int day) =>
        await Assert.That(EasterSunday.Of(year)).IsEqualTo(new DateOnly(year, month, day));
}
