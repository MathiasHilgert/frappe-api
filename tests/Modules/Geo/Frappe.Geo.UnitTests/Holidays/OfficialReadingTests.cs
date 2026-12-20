using Frappe.Geo.Application.Holidays.RefreshHolidays;
using Frappe.Geo.Application.Ports;

namespace Frappe.Geo.UnitTests.Holidays;

public sealed class OfficialReadingTests
{
    [Test]
    public async Task File_GivesTheHolidaysOfItsYear_InTheCategoriesOfTheCountry()
    {
        var edition = OfficialReading.Read(
            HolidayFixtures.Book(),
            2026,
            File(
                "2026",
                new(new DateOnly(2026, 3, 23), "Puente", "turistico"),
                new(new DateOnly(2027, 1, 1), "Año Nuevo", "inamovible")
            )
        );

        var entry = edition.Value.Entries.Single();
        await Assert.That(entry).IsEqualTo(new(new DateOnly(2026, 3, 23), "Puente", "tourism"));
        await Assert.That(edition.Value.Year).IsEqualTo(2026);
        await Assert.That(edition.Value.Version).IsEqualTo("sha256:1");
        await Assert.That(edition.Value.Language).IsEqualTo("es");
        await Assert.That(edition.Value.Source).IsEqualTo("https://ministry.test/2026.json");
    }

    [Test]
    [Arguments("2025", "it covers 2025, not 2026.")]
    [Arguments(null, "it covers no year, not 2026.")]
    public async Task FileOfAnotherYear_IsNotUsed(string? coverage, string problem)
    {
        var result = OfficialReading.Read(
            HolidayFixtures.Book(),
            2026,
            File(coverage, new OfficialLine(new DateOnly(2026, 1, 1), "Año Nuevo", "inamovible"))
        );

        await Assert.That(result.Error.Code).IsEqualTo(OfficialReading.UnreadableCode);
        await Assert
            .That(result.Error.Message)
            .IsEqualTo($"The official file https://ministry.test/2026.json (sha256:1) was not used: {problem}");
    }

    [Test]
    [Arguments(false, "Año Nuevo", "inamovible", "a line has no date or no name.")]
    [Arguments(true, " ", "inamovible", "a line has no date or no name.")]
    [Arguments(true, "Año Nuevo", "festivo", "the type 'festivo' is not one the holidays file knows.")]
    [Arguments(true, "Año Nuevo", null, "the type '' is not one the holidays file knows.")]
    public async Task LineThatCannotBeRead_LeavesTheWholeFileUnused(
        bool dated,
        string name,
        string? type,
        string problem
    )
    {
        var result = OfficialReading.Read(
            HolidayFixtures.Book(),
            2026,
            File(
                "2026",
                new(new DateOnly(2026, 5, 1), "Trabajador", "inamovible"),
                new(dated ? new DateOnly(2026, 1, 1) : null, name, type)
            )
        );

        await Assert.That(result.Error.Message).EndsWith(problem);
    }

    [Test]
    public async Task LineLongerThanAnyHolidayName_OrType_LeavesTheWholeFileUnused()
    {
        var longName = OfficialReading.Read(
            HolidayFixtures.Book(),
            2026,
            File("2026", new OfficialLine(new DateOnly(2026, 1, 1), new string('a', 201), "inamovible"))
        );
        var longType = OfficialReading.Read(
            HolidayFixtures.Book(),
            2026,
            File("2026", new OfficialLine(new DateOnly(2026, 1, 1), "Año Nuevo", new string('t', 41)))
        );

        await Assert.That(longName.Error.Message).EndsWith("a line has a name longer than 200 characters.");
        await Assert.That(longType.Error.Message).EndsWith("a line has a type longer than 40 characters.");
        await Assert.That(longType.Error.Message).DoesNotContain("ttt");
    }

    [Test]
    public async Task FileInNoLanguage_IsNotUsed()
    {
        var result = OfficialReading.Read(
            HolidayFixtures.Book(),
            2026,
            new OfficialFile("2026", "https://ministry.test/2026.json", "sha256:1", "not a tag!", [])
        );

        await Assert.That(result.Error.Message).EndsWith("its language is not a language tag.");
    }

    [Test]
    public async Task AnswerThatWasNotRead_IsNamedByItsAddressAlone() =>
        await Assert
            .That(OfficialReading.Unreadable("https://ministry.test/2026.json", version: null, "it is broken.").Message)
            .IsEqualTo("The official file https://ministry.test/2026.json was not used: it is broken.");

    [Test]
    public async Task FileWithNoHolidayOfItsYear_IsNotUsed()
    {
        var result = OfficialReading.Read(
            HolidayFixtures.Book(),
            2026,
            File("2026", new OfficialLine(new DateOnly(2027, 1, 1), "Año Nuevo", "inamovible"))
        );

        await Assert.That(result.Error.Message).EndsWith("it lists no holiday of its year.");
    }

    private static OfficialFile File(string? coverage, params OfficialLine[] lines) =>
        new(coverage, "https://ministry.test/2026.json", "sha256:1", "es", lines);
}
