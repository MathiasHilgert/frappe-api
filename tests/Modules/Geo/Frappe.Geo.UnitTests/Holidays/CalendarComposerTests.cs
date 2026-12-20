using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Holidays;
using Frappe.Platform.Domain;
using static Frappe.Geo.UnitTests.Holidays.HolidayFixtures;

namespace Frappe.Geo.UnitTests.Holidays;

public sealed class CalendarComposerTests
{
    [Test]
    public async Task YearWithNoOfficialFile_ComesFromTheRules_ProvisionalWhereADecreeCouldChangeIt()
    {
        var edition = CalendarComposer.Compose(Book(), 2027, official: null);

        await Assert.That(edition.Status).IsEqualTo(CalendarStatus.Provisional);
        await Assert.That(edition.Source).IsEqualTo(CalendarComposer.Rules);
        await Assert.That(edition.SourceVersion).IsNull();
        await Assert.That(edition.IsAccepted).IsFalse();
        await Assert.That(Holiday(edition, "flag").Date).IsEqualTo(new DateOnly(2027, 6, 21));
        await Assert.That(Holiday(edition, "flag").IsProvisional).IsTrue();
        await Assert.That(Holiday(edition, "mothers-day").IsProvisional).IsFalse();
        await Assert.That(edition.Holidays.Count).IsEqualTo(6);
    }

    [Test]
    public async Task OfficialFile_NamesItsLines_WithTheRuleWhoseNameStartsThemLongest()
    {
        var edition = CalendarComposer.Compose(
            Book(),
            2026,
            Official(
                2026,
                new OfficialEntry(new(2026, 1, 1), "Año  nuevo", "holiday"),
                new OfficialEntry(new(2026, 9, 12), "AÑO NUEVO JUDÍO (b)", "non-working"),
                new OfficialEntry(new(2026, 6, 15), "Paso a la Inmortalidad (17/6)", "holiday"),
                new OfficialEntry(new(2026, 7, 10), "Día no laborable con fines turísticos", "tourism"),
                new OfficialEntry(new(2026, 12, 25), "Navidad", "holiday")
            )
        );

        await Assert.That(edition.Status).IsEqualTo(CalendarStatus.Official);
        await Assert.That(edition.SourceVersion).IsEqualTo("sha256:abc");
        await Assert.That(Holiday(edition, "new-year").Date).IsEqualTo(new DateOnly(2026, 1, 1));
        await Assert.That(Holiday(edition, "rosh-hashanah").Date).IsEqualTo(new DateOnly(2026, 9, 12));
        await Assert.That(Holiday(edition, "flag").OriginalDate).IsEqualTo(new DateOnly(2026, 6, 17));
        await Assert.That(Holiday(edition, "flag").IsProvisional).IsFalse();
        var tourism = Holiday(edition, "tourism-07-10");
        await Assert.That(tourism.Name.In("es")).IsEqualTo("Día no laborable con fines turísticos");
        await Assert.That(tourism.Category).IsEqualTo("tourism");

        // The file speaks for its categories: a rule it does not list is not a holiday that year.
        await Assert
            .That(edition.Holidays.Any(holiday => string.Equals(holiday.Key, "independence", StringComparison.Ordinal)))
            .IsFalse();
        await Assert.That(Holiday(edition, "mothers-day").Date).IsEqualTo(new DateOnly(2026, 10, 18));
    }

    [Test]
    public async Task OfficialLine_ThatAMovesAHoliday_KeepsTheDayItCommemorates()
    {
        var edition = CalendarComposer.Compose(
            Book(),
            2026,
            Official(2026, new OfficialEntry(new(2026, 12, 24), "Navidad", "holiday"))
        );

        await Assert.That(Holiday(edition, "christmas").Date).IsEqualTo(new DateOnly(2026, 12, 24));
        await Assert.That(Holiday(edition, "christmas").OriginalDate).IsEqualTo(new DateOnly(2026, 12, 25));
    }

    [Test]
    public async Task LunarDay_IsWhereTheFileSaysIt_WithNoDayItMovedFrom()
    {
        var edition = CalendarComposer.Compose(
            Book(),
            2026,
            Official(2026, new OfficialEntry(new(2026, 9, 13), "Año Nuevo Judío", "non-working"))
        );

        await Assert.That(Holiday(edition, "rosh-hashanah").Date).IsEqualTo(new DateOnly(2026, 9, 13));
        await Assert.That(Holiday(edition, "rosh-hashanah").OriginalDate).IsNull();
    }

    [Test]
    public async Task Book_CountsItsDaysWhereTheCountryIs()
    {
        var book = Book() with { TimeZone = "America/Argentina/Buenos_Aires" };

        await Assert.That(book.Today(new(2027, 1, 1, 2, 59, 0, TimeSpan.Zero))).IsEqualTo(new DateOnly(2026, 12, 31));
        await Assert.That(book.Today(new(2027, 1, 1, 3, 0, 0, TimeSpan.Zero))).IsEqualTo(new DateOnly(2027, 1, 1));
    }

    [Test]
    public async Task Division_HasTheHolidaysOfItsOwnLaw_FinalAndApartFromTheCountrys()
    {
        var north = new DivisionCode("ZZ-1");
        var book = Book(reviewed: [new(2027, "founding", new DateOnly(2027, 4, 5), null, null, north)]) with
        {
            Rules =
            [
                .. Book().Rules,
                Christmas with
                {
                    Key = "founding",
                    Date = Fixed(4, 3),
                    Division = north,
                },
                Christmas with
                {
                    Key = "patron",
                    Date = Fixed(8, 30),
                    Division = new DivisionCode("ZZ-2"),
                },
            ],
        };

        var country = CalendarComposer.Compose(book, 2027, official: null);
        var division = CalendarComposer.Compose(book, 2027, official: null, north);
        var untouched = CalendarComposer.Compose(book, 2028, official: null, north);

        await Assert.That(book.PlacesIn(2027).SequenceEqual([null, north, new DivisionCode("ZZ-2")])).IsTrue();
        await Assert.That(untouched.Status).IsEqualTo(CalendarStatus.Reviewed);
        await Assert.That(country.Holidays.Count).IsEqualTo(6);
        await Assert.That(country.Status).IsEqualTo(CalendarStatus.Provisional);
        await Assert.That(division.Holidays.Select(holiday => holiday.Key)).IsEquivalentTo(["founding"]);
        await Assert.That(division.Status).IsEqualTo(CalendarStatus.Reviewed);
        await Assert.That(Holiday(division, "founding").Date).IsEqualTo(new DateOnly(2027, 4, 5));
        await Assert.That(Holiday(untouched, "founding").Date).IsEqualTo(new DateOnly(2028, 4, 3));

        // No official file speaks for a division: what its law says is final.
        await Assert.That(Holiday(untouched, "founding").IsProvisional).IsFalse();
        await Assert.That(Holiday(country, "christmas").IsProvisional).IsTrue();
    }

    [Test]
    public async Task OfficialFile_NeverNamesTheHolidayOfADivision()
    {
        var book = Book() with
        {
            Rules = [Christmas with { Key = "local-christmas", Division = new DivisionCode("ZZ-1") }, .. Book().Rules],
        };
        var official = Official(2026, new OfficialEntry(new(2026, 12, 25), "Navidad", "holiday"));

        var country = CalendarComposer.Compose(book, 2026, official);
        var division = CalendarComposer.Compose(book, 2026, official, new DivisionCode("ZZ-1"));

        // The rule of the division comes first and has the same name: the line is still the country's.
        await Assert.That(country.Holidays.Select(holiday => holiday.Key)).Contains("christmas");
        await Assert.That(country.Holidays.Select(holiday => holiday.Key)).DoesNotContain("local-christmas");
        await Assert.That(division.Holidays.Select(holiday => holiday.Key)).IsEquivalentTo(["local-christmas"]);
    }

    [Test]
    public async Task DivisionThatOnlyACorrectionNames_KeepsACalendarThatYearAlone()
    {
        var south = new DivisionCode("ZZ-3");
        var fair = LocalizedText
            .Create(new Dictionary<string, string>(StringComparer.Ordinal) { ["en"] = "Fair" })
            .Value;
        var book = Book(reviewed: [new(2027, "fair", new DateOnly(2027, 9, 1), fair, "holiday", south)]);

        var edition = CalendarComposer.Compose(book, 2027, official: null, south);

        await Assert.That(book.PlacesIn(2027).SequenceEqual([null, south])).IsTrue();
        await Assert.That(book.PlacesIn(2028).SequenceEqual([null])).IsTrue();
        await Assert.That(Holiday(edition, "fair").Date).IsEqualTo(new DateOnly(2027, 9, 1));
        await Assert.That(CalendarEdition.Retired.Holidays.Count).IsEqualTo(0);
    }

    [Test]
    public async Task TwoLinesOfOneDayThatNoRuleNames_AreOneHoliday()
    {
        var edition = CalendarComposer.Compose(
            Book(),
            2026,
            Official(
                2026,
                new OfficialEntry(new(2026, 11, 9), "Visita", "holiday"),
                new OfficialEntry(new(2026, 11, 9), "Visita, segundo anuncio", "holiday")
            )
        );

        await Assert
            .That(
                edition.Holidays.Count(holiday => string.Equals(holiday.Key, "holiday-11-09", StringComparison.Ordinal))
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task ReviewedFile_MovesAddsAndRemoves_AndHasTheLastWord()
    {
        var book = Book(
            reviewed:
            [
                new(2027, "flag", new DateOnly(2027, 6, 17), null, null),
                new(2027, "christmas", null, null, null),
                new(2027, "census", new DateOnly(2027, 5, 18), Text("Census"), "holiday"),
                new(2027, "nameless", new DateOnly(2027, 5, 19), null, null),
                new(2028, "new-year", null, null, null),
            ]
        );

        var edition = CalendarComposer.Compose(book, 2027, official: null);

        await Assert.That(edition.Status).IsEqualTo(CalendarStatus.Reviewed);
        await Assert.That(edition.Source).IsEqualTo($"{CalendarComposer.Rules}, {CalendarComposer.ReviewedFile}");
        await Assert.That(Holiday(edition, "flag").Date).IsEqualTo(new DateOnly(2027, 6, 17));
        // Back on the day it commemorates, it has no other day to remember.
        await Assert.That(Holiday(edition, "flag").OriginalDate).IsNull();
        await Assert.That(Holiday(edition, "flag").IsProvisional).IsFalse();
        await Assert
            .That(edition.Holidays.Any(holiday => string.Equals(holiday.Key, "christmas", StringComparison.Ordinal)))
            .IsFalse();
        await Assert.That(Holiday(edition, "census").Category).IsEqualTo("holiday");
        await Assert
            .That(edition.Holidays.Any(holiday => string.Equals(holiday.Key, "nameless", StringComparison.Ordinal)))
            .IsFalse();
        await Assert.That(Holiday(edition, "new-year").Date).IsEqualTo(new DateOnly(2027, 1, 1));
    }

    [Test]
    public async Task ReviewedDay_OfAHolidayTheOfficialFileLeftOut_IsKept_WithWhatItsRuleSays()
    {
        var book = Book(reviewed: [new(2026, "independence", new DateOnly(2026, 7, 10), null, null)]);

        var edition = CalendarComposer.Compose(
            book,
            2026,
            Official(2026, new OfficialEntry(new(2026, 1, 1), "Año nuevo", "holiday"))
        );

        // The file speaks for the category and does not list it; the correction names only a key and a day.
        var independence = Holiday(edition, "independence");
        await Assert.That(independence.Date).IsEqualTo(new DateOnly(2026, 7, 10));
        await Assert.That(independence.OriginalDate).IsEqualTo(new DateOnly(2026, 7, 9));
        await Assert.That(independence.Name).IsEqualTo(Text("independence"));
        await Assert.That(independence.Category).IsEqualTo("holiday");
        await Assert.That(independence.IsProvisional).IsFalse();
    }

    [Test]
    public async Task ReviewedMove_OfAHolidayOnItsOwnDay_HasNoOtherDayToRemember()
    {
        var book = Book(reviewed: [new(2027, "christmas", new DateOnly(2027, 12, 25), Text("Xmas"), "special")]);

        var christmas = Holiday(CalendarComposer.Compose(book, 2027, official: null), "christmas");

        await Assert.That(christmas.OriginalDate).IsNull();
        await Assert.That(christmas.Name).IsEqualTo(Text("Xmas"));
        await Assert.That(christmas.Category).IsEqualTo("special");
    }

    [Test]
    public async Task OfficialFile_IsAccepted_OnlyInTheVersionAndYearAPersonNamed()
    {
        var official = Official(2026, new OfficialEntry(new(2026, 1, 1), "Año Nuevo", "holiday"));

        var named = CalendarComposer.Compose(Book(accepted: [new(2026, "sha256:abc")]), 2026, official);
        var otherYear = CalendarComposer.Compose(Book(accepted: [new(2027, "sha256:abc")]), 2026, official);
        var otherVersion = CalendarComposer.Compose(Book(accepted: [new(2026, "sha256:def")]), 2026, official);

        await Assert.That(named.IsAccepted).IsTrue();
        await Assert.That(otherYear.IsAccepted).IsFalse();
        await Assert.That(otherVersion.IsAccepted).IsFalse();
    }

    [Test]
    public async Task Names_AreComparedWithoutCaseAccentsOrDoubleSpaces() =>
        await Assert.That(CalendarComposer.Folded("  Día de la  RAZA ")).IsEqualTo("dia de la raza");

    private static HolidayDraft Holiday(CalendarEdition edition, string key) =>
        edition.Holidays.Single(holiday => string.Equals(holiday.Key, key, StringComparison.Ordinal));
}
