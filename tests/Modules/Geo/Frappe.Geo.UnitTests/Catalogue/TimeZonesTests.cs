using Frappe.Geo.Infrastructure.Persistence.Catalogue;

namespace Frappe.Geo.UnitTests.Catalogue;

public sealed class TimeZonesTests
{
    private static readonly CountryFile Country = new(
        new(StringComparer.Ordinal) { ["en"] = "Zedland" },
        ["USD"],
        ["Etc/UTC", "Etc/GMT+3"],
        [
            new("region", new(StringComparer.Ordinal) { ["en"] = "Region" }),
            new("town", new(StringComparer.Ordinal) { ["en"] = "Town" }),
        ]
    );

    [Test]
    public async Task Division_TakesItsOwnZone_OrTheNearestAbove_OrTheDefaultOfItsCountry()
    {
        DivisionLine[] lines =
        [
            new("ZZ-1", "region", "North", null, "Etc/GMT+3"),
            new("ZZ-1-A", "town", "Alfa", "ZZ-1", null),
            new("ZZ-2", "region", "South", null, null),
            new("ZZ-2-B", "town", "Bravo", "ZZ-2", null),
        ];

        var zones = TimeZones.Of("ZZ", Country, lines);

        await Assert.That(zones["ZZ-1"]).IsEqualTo("Etc/GMT+3");
        await Assert.That(zones["ZZ-1-A"]).IsEqualTo("Etc/GMT+3");
        await Assert.That(zones["ZZ-2"]).IsEqualTo("Etc/UTC");
        await Assert.That(zones["ZZ-2-B"]).IsEqualTo("Etc/UTC");
    }

    [Test]
    [Arguments(null, null)]
    [Arguments("Etc/GMT+3", null)]
    [Arguments("Etc/GMT+3", "Etc/UTC")]
    public async Task DivisionThatHangsFromItself_IsRefused_WithAZoneOfItsOwnOrNot(string? north, string? south)
    {
        DivisionLine[] lines =
        [
            new("ZZ-1", "region", "North", "ZZ-2", north),
            new("ZZ-2", "region", "South", "ZZ-1", south),
        ];

        var failure = await Assert.That(() => TimeZones.Of("ZZ", Country, lines)).Throws<CatalogueFileException>();

        await Assert.That(failure!.Message).Contains("hangs from itself");
        await Assert.That(failure.Message).Contains("divisions/ZZ.tsv");
    }
}
