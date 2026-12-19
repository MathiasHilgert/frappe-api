using System.Net;
using System.Text.Json;
using Frappe.Geo.Domain.Holidays;
using Frappe.Geo.Infrastructure.Persistence.Catalogue;
using Npgsql;

namespace Frappe.Geo.IntegrationTests;

/// <summary>
/// The catalogue is what its reviewed files say, and only the Migrator writes it. These tests run the Migrator, so
/// they take turns; none of them touches a row of Argentina.
/// </summary>
[ClassDataSource<GeoApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(nameof(CatalogueLoadTests))]
public sealed class CatalogueLoadTests(GeoApp app)
{
    private const string Country = """
        {
          "name": { "en": "Zedland" },
          "currencies": ["USD"],
          "timeZones": ["Etc/UTC", "Etc/GMT+3"],
          "divisionKinds": [
            { "code": "region", "name": { "en": "Region", "es": "Región" } },
            { "code": "town", "name": { "en": "Town" } }
          ]
        }
        """;

    private const string CountryWithVillages = """
        {
          "name": { "en": "Zedland" },
          "currencies": ["USD"],
          "timeZones": ["Etc/UTC", "Etc/GMT+3"],
          "divisionKinds": [
            { "code": "region", "name": { "en": "Region", "es": "Región" } },
            { "code": "town", "name": { "en": "Town" } },
            { "code": "village", "name": { "en": "Village" } }
          ]
        }
        """;

    private const string Header = "code\tkind\tname\tparent\ttimeZone\n";
    private const string Places = "code\tname\tdivision\tgovernment\ttimeZone\tpartOf\n";

    [Test]
    public async Task Argentina_HoldsEveryLineOfItsFile()
    {
        var lines = await ArgentinaFile.DivisionsAsync();

        var stored = await app.ScalarAsRuntimeAsync<long>(
            tenant: null,
            "SELECT count(*) FROM geo.divisions WHERE country = 'AR' AND NOT is_retired"
        );
        var levels = await app.ScalarAsRuntimeAsync<string>(
            tenant: null,
            """
            SELECT string_agg(kind || '=' || total, ',' ORDER BY kind)
            FROM (SELECT kind, count(*) AS total FROM geo.divisions WHERE country = 'AR' GROUP BY kind) AS levels
            """
        );

        await Assert.That(stored).IsEqualTo(lines.Count);
        await Assert
            .That(levels)
            .IsEqualTo(
                string.Join(
                    ',',
                    lines
                        .GroupBy(line => line.Kind, StringComparer.Ordinal)
                        .OrderBy(level => level.Key, StringComparer.Ordinal)
                        .Select(level => $"{level.Key}={level.Count()}")
                )
            );
        await Assert
            .That(lines.Count(line => string.Equals(line.Kind, "province", StringComparison.Ordinal)))
            .IsEqualTo(24);
    }

    [Test]
    public async Task Argentina_HoldsEveryLocalityOfItsFile_EachInADivisionOfItsOwn()
    {
        var lines = await ArgentinaFile.LocalitiesAsync();

        var stored = await app.ScalarAsRuntimeAsync<long>(
            tenant: null,
            "SELECT count(*) FROM geo.localities WHERE country = 'AR' AND NOT is_retired"
        );
        var mixed = await app.ScalarAsRuntimeAsync<long>(
            tenant: null,
            "SELECT count(*) FROM geo.localities AS place JOIN geo.divisions AS division ON division.id = place.id"
        );
        var governed = await app.ScalarAsRuntimeAsync<long>(
            tenant: null,
            "SELECT count(*) FROM geo.localities WHERE country = 'AR' AND government IS NOT NULL"
        );

        await Assert.That(lines.Count).IsGreaterThan(4000);
        await Assert.That(stored).IsEqualTo(lines.Count);
        await Assert.That(mixed).IsEqualTo(0);
        await Assert.That(governed).IsEqualTo(lines.Count(line => line.Government is not null));
    }

    [Test]
    public async Task LocalityThatIsAPieceOfAnother_NamesItsWhole_AsItsFileDoes()
    {
        var lines = await ArgentinaFile.LocalitiesAsync();
        var parts = await app.ScalarAsRuntimeAsync<long>(
            tenant: null,
            "SELECT count(*) FROM geo.localities WHERE country = 'AR' AND part_of IS NOT NULL"
        );
        var whole = await app.ScalarAsRuntimeAsync<string>(
            tenant: null,
            "SELECT part_of FROM geo.localities WHERE id = 'AR-1401401003'"
        );

        await Assert.That(parts).IsGreaterThan(600);
        await Assert.That(parts).IsEqualTo(lines.Count(line => line.PartOf is not null));
        await Assert.That(whole).IsEqualTo("AR-14014010");

        // A city that is its own province is a locality too, and its neighbourhoods are its pieces.
        var neighbourhoods = await app.ScalarAsRuntimeAsync<long>(
            tenant: null,
            "SELECT count(*) FROM geo.localities WHERE part_of = 'AR-02000010'"
        );
        var city = await app.ScalarAsRuntimeAsync<string>(
            tenant: null,
            "SELECT division FROM geo.localities WHERE id = 'AR-02000010'"
        );
        await Assert.That(neighbourhoods).IsEqualTo(49);
        await Assert.That(city).IsEqualTo("AR-02");
    }

    [Test]
    [Arguments("countries (id, name, is_retired) VALUES ('XX', '{}', false)")]
    [Arguments("currencies (id, name, decimals, is_retired) VALUES ('XXX', '{}', 2, false)")]
    [Arguments("languages (id, name, own_name, direction, is_retired) VALUES ('xx', '{}', 'x', 'ltr', false)")]
    [Arguments("division_kinds (country, code, name, level) VALUES ('AR', 'x', '{}', 9)")]
    [Arguments("country_time_zones (country, zone, is_default) VALUES ('AR', 'Etc/UTC', false)")]
    [Arguments("country_currencies (country, currency, is_default) VALUES ('AR', 'ARS', false)")]
    [Arguments(
        "holiday_categories (country, code, name, is_day_off, is_retired) VALUES ('AR', 'x', '{}', true, false)"
    )]
    [Arguments(
        "divisions (id, country, kind, name, search_name, time_zone, is_retired) VALUES ('AR-X', 'AR', 'province', 'x', 'x', 'Etc/UTC', false)"
    )]
    [Arguments(
        "localities (id, country, name, search_name, division, time_zone, is_retired) VALUES ('AR-X', 'AR', 'x', 'x', 'AR-14', 'Etc/UTC', false)"
    )]
    public async Task Application_CannotChangeTheCatalogue(string row)
    {
        var act = async () => await app.ScalarAsRuntimeAsync<string>(tenant: null, $"INSERT INTO geo.{row}");

        var exception = await Assert.That(act).Throws<PostgresException>();
        await Assert.That(exception!.SqlState).IsEqualTo(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Test]
    public async Task CountryMadeOfFilesAlone_IsServedWithItsOwnLevels_AndWhatLeavesItsFilesIsRetired()
    {
        const string towns = "ZZ-1\tregion\tNorth\t\tEtc/GMT+3\nZZ-2\tregion\tSouth\nZZ-2-B\ttown\tBravo\tZZ-2\n";

        await MigrateWithAsync(Files(Header + towns + "ZZ-1-A\ttown\tÁlfa\tZZ-1\n", CountryWithVillages));
        var before = await GetAsync("v1/countries/ZZ");
        await Assert
            .That(CountryRouteTests.Strings(before.GetProperty("divisionKinds"), "code"))
            .IsEquivalentTo(["region", "town", "village"], CollectionOrdering.Matching);

        await Assert.That(before.GetProperty("timeZones")[0].GetProperty("id").GetString()).IsEqualTo("Etc/UTC");
        await Assert
            .That((await GetAsync("v1/countries/ZZ/divisions/ZZ-1-A")).GetProperty("timeZone").GetString())
            .IsEqualTo("Etc/GMT+3");
        await Assert
            .That((await GetAsync("v1/countries/ZZ/divisions/ZZ-2-B")).GetProperty("timeZone").GetString())
            .IsEqualTo("Etc/UTC");
        var found = await GetAsync("v1/countries/ZZ/divisions?kind=town&search=alfa");
        await Assert.That(CountryRouteTests.Strings(found.GetProperty("items"), "code")).IsEquivalentTo(["ZZ-1-A"]);

        await MigrateWithAsync(Files(Header + towns));

        var gone = await GetAsync("v1/countries/ZZ/divisions/ZZ-1-A");
        var listed = await GetAsync("v1/countries/ZZ/divisions?kind=town");
        var country = await GetAsync("v1/countries/ZZ");
        await Assert
            .That(CountryRouteTests.Strings(country.GetProperty("divisionKinds"), "code"))
            .IsEquivalentTo(["region", "town"], CollectionOrdering.Matching);
        await Assert.That(gone.GetProperty("isRetired").GetBoolean()).IsTrue();
        await Assert.That(gone.GetProperty("name").GetString()).IsEqualTo("Álfa");
        await Assert.That(CountryRouteTests.Strings(listed.GetProperty("items"), "code")).IsEquivalentTo(["ZZ-2-B"]);

        await app.MigrateAsync(FrappeApp.RuntimeRole);

        var countries = await GetAsync("v1/countries?pageSize=100");
        var retired = await GetAsync("v1/countries/ZZ");
        await Assert.That(retired.GetProperty("isRetired").GetBoolean()).IsTrue();
        await Assert.That(CountryRouteTests.Strings(retired.GetProperty("currencies"), "code")).IsEquivalentTo(["USD"]);
        await Assert.That(retired.GetProperty("timeZones").GetArrayLength()).IsEqualTo(2);
        await Assert
            .That(CountryRouteTests.Strings(retired.GetProperty("divisionKinds"), "code"))
            .IsEquivalentTo(["region", "town"], CollectionOrdering.Matching);
        await Assert.That(CountryRouteTests.Strings(countries.GetProperty("items"), "code")).DoesNotContain("ZZ");
        await Assert.That((await GetAsync("v1/countries/AR")).GetProperty("isRetired").GetBoolean()).IsFalse();
    }

    [Test]
    public async Task LocalitiesOfACountryMadeOfFilesAlone_AreFoundUnderAnyLevelAboveThem_HoweverDeep()
    {
        // Three levels, where Argentina has two: nothing counts them.
        const string levels =
            "QQ-1\tregion\tNorth\t\tEtc/GMT+3\nQQ-1-A\ttown\tAlfa\tQQ-1\nQQ-1-A-1\tvillage\tUno\tQQ-1-A\n";
        const string other = "QQ-2\tregion\tSouth\nQQ-2-B\ttown\tBravo\tQQ-2\n";
        const string places =
            "QQ-P1\tÓld Port\tQQ-1-A-1\nQQ-P2\tHill\tQQ-1-A\t\tEtc/UTC\nQQ-P3\tFord\tQQ-2-B\tQQ-1-A\n";
        MadeUpFiles files = new(
            new(StringComparer.Ordinal)
            {
                ["countries/QQ.json"] = CountryWithVillages,
                ["divisions/QQ.tsv"] = Header + levels + other,
                ["localities/QQ.tsv"] = Places + places,
            }
        );

        await MigrateWithAsync(files);

        await Assert
            .That(await CodesAsync("v1/countries/QQ/localities?division=QQ-1"))
            .IsEquivalentTo(["QQ-P1", "QQ-P2", "QQ-P3"]);
        await Assert
            .That(await CodesAsync("v1/countries/QQ/localities?division=QQ-1-A"))
            .IsEquivalentTo(["QQ-P1", "QQ-P2", "QQ-P3"]);
        await Assert.That(await CodesAsync("v1/countries/QQ/localities?division=QQ-1-A-1")).IsEquivalentTo(["QQ-P1"]);
        await Assert.That(await CodesAsync("v1/countries/QQ/localities?division=QQ-2")).IsEquivalentTo(["QQ-P3"]);
        await Assert.That(await CodesAsync("v1/countries/QQ/localities?search=old")).IsEquivalentTo(["QQ-P1"]);
        await Assert
            .That((await GetAsync("v1/countries/QQ/localities/QQ-P1")).GetProperty("timeZone").GetString())
            .IsEqualTo("Etc/GMT+3");
        await Assert
            .That((await GetAsync("v1/countries/QQ/localities/QQ-P2")).GetProperty("timeZone").GetString())
            .IsEqualTo("Etc/UTC");

        await PlacesAboveArePlainToSeeAsync();

        files = new(
            new(StringComparer.Ordinal)
            {
                ["countries/QQ.json"] = CountryWithVillages,
                ["divisions/QQ.tsv"] = Header + levels + other,
                ["localities/QQ.tsv"] = Places + "QQ-P2\tHill\tQQ-1-A\n",
            }
        );
        await MigrateWithAsync(files);

        var gone = await GetAsync("v1/countries/QQ/localities/QQ-P1");
        await Assert.That(gone.GetProperty("isRetired").GetBoolean()).IsTrue();
        await Assert.That(gone.GetProperty("name").GetString()).IsEqualTo("Óld Port");
        await Assert.That(CountryRouteTests.Chain(gone).Length).IsEqualTo(3);
        await Assert.That(await CodesAsync("v1/countries/QQ/localities")).IsEquivalentTo(["QQ-P2"]);
        await app.MigrateAsync(FrappeApp.RuntimeRole);
    }

    [Test]
    public async Task CodeThatWasOfOneThing_IsNeverGivenToTheOther_EvenOnceItIsRetired()
    {
        // Another module may still hold the code of what was retired: it must not start to mean something else.
        const string region = "WW-1\tregion\tNorth\n";
        static MadeUpFiles Of(string divisions, string localities) =>
            new(
                new(StringComparer.Ordinal)
                {
                    ["countries/WW.json"] = Country,
                    ["divisions/WW.tsv"] = Header + divisions,
                    ["localities/WW.tsv"] = Places + localities,
                }
            );
        await MigrateWithAsync(Of(region + "WW-2\tregion\tSouth\n", "WW-P\tPort\tWW-1\n"));
        await MigrateWithAsync(Of(region, string.Empty));

        var division = await Assert
            .That(async () => await MigrateWithAsync(Of(region + "WW-P\tregion\tPort\n", string.Empty)))
            .Throws<CatalogueFileException>();
        var locality = await Assert
            .That(async () => await MigrateWithAsync(Of(region, "WW-2\tSouth\tWW-1\n")))
            .Throws<CatalogueFileException>();

        await Assert.That(division!.Message).Contains("divisions/WW.tsv");
        await Assert.That(division.Message).Contains("WW-P was the code of a locality");
        await Assert.That(locality!.Message).Contains("localities/WW.tsv");
        await Assert.That(locality.Message).Contains("WW-2 was the code of a division");
        await Assert
            .That((await GetAsync("v1/countries/WW/divisions/WW-2")).GetProperty("isRetired").GetBoolean())
            .IsTrue();
        await app.MigrateAsync(FrappeApp.RuntimeRole);
    }

    [Test]
    [Arguments("YY-1\tcanton\tNowhere\n", "a level its country does not name")]
    [Arguments("YY-1\tregion\tNowhere\tYY-9\n", "unknown parent")]
    [Arguments("YY-1\tregion\tNowhere\t\tEurope/Paris\n", "time zone its country does not list")]
    [Arguments("XX-1\tregion\tNowhere\n", "does not start with its country")]
    [Arguments("YY-1a\tregion\tNowhere\n", "lower-case")]
    [Arguments("YY-1\tregion\tNowhere\nYY-1\tregion\tAgain\n", "listed twice")]
    public async Task FileThatContradictsItself_StopsTheMigrator_AndNothingOfItIsLoaded(string lines, string says)
    {
        MadeUpFiles files = new(
            new(StringComparer.Ordinal) { ["countries/YY.json"] = Country, ["divisions/YY.tsv"] = Header + lines }
        );

        var act = async () => await MigrateWithAsync(files);

        var exception = await Assert.That(act).Throws<CatalogueFileException>();
        await Assert.That(exception!.Message).Contains(says);
        await Assert.That(exception.Message).Contains("divisions/YY.tsv");
        using var client = app.Http();
        using var response = await client.GetAsync(new Uri("v1/countries/YY", UriKind.Relative));
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task HolidaysOfACountryMadeOfFilesAlone_AreItsOwnCategoriesAndRules()
    {
        var files = Files(Header + "ZZ-1\tregion\tNorth\n");
        files.Add("holidays/ZZ.json", Holidays(Rule("pi-day", "rest", """ "kind": "fixed", "month": 3, "day": 14 """)));

        await MigrateWithAsync(files);

        var categories = await app.ScalarAsRuntimeAsync<string>(
            tenant: null,
            "SELECT string_agg(code || '=' || is_day_off, ',' ORDER BY code) FROM geo.holiday_categories WHERE country = 'ZZ'"
        );
        var books = await new HolidayBookFiles(
            new CatalogueReader([.. app.Services.GetServices<ICatalogueFiles>(), files])
        ).ReadAsync(CancellationToken.None);
        var year = CalendarComposer.Compose(
            books.Single(book => string.Equals(book.Country.Value, "ZZ", StringComparison.Ordinal)),
            2027,
            official: null
        );
        await Assert.That(categories).IsEqualTo("rest=true,shop=false");
        await Assert
            .That(year.Holidays.Select(holiday => (holiday.Key, holiday.Date)))
            .IsEquivalentTo([("pi-day", new DateOnly(2027, 3, 14))]);
    }

    [Test]
    [Arguments(
        "pi-day",
        "party",
        """ "kind": "fixed", "month": 3, "day": 14 """,
        "of a category the file does not list"
    )]
    [Arguments("pi-day", "rest", """ "kind": "fixed", "month": 2, "day": 30 """, "a day its month never has")]
    [Arguments("pi-day", "rest", """ "kind": "fixed", "month": 13, "day": 1 """, "out of range")]
    [Arguments("pi-day", "rest", """ "kind": "lunar", "month": 3, "day": 1 """, "a kind no rule knows")]
    [Arguments("pi-day", "rest", """ "kind": "hebrew", "month": 1, "day": 31 """, "a day its month never has")]
    [Arguments("rest-03-14", "rest", """ "kind": "fixed", "month": 3, "day": 14 """, "the job could give another")]
    [Arguments("", "rest", """ "kind": "fixed", "month": 3, "day": 14 """, "has no key")]
    [Arguments(
        "pi-day",
        "rest",
        """ "kind": "nth-weekday", "month": 3, "week": 1, "weekday": "3" """,
        "names no weekday"
    )]
    [Arguments(
        "pi-day",
        "rest",
        """ "kind": "nth-weekday", "month": 3, "week": 5, "weekday": "monday" """,
        "a week every month does not have"
    )]
    [Arguments(
        "pi-day",
        "rest",
        """ "kind": "nth-weekday", "month": 3, "week": 1, "weekday": "someday" """,
        "names no weekday"
    )]
    public async Task HolidayFileThatContradictsItself_StopsTheMigrator(
        string key,
        string category,
        string date,
        string says
    )
    {
        var files = Files(Header + "ZZ-1\tregion\tNorth\n");
        files.Add("holidays/ZZ.json", Holidays(Rule(key, category, date)));

        var act = async () => await MigrateWithAsync(files);

        var exception = await Assert.That(act).Throws<CatalogueFileException>();
        await Assert.That(exception!.Message).Contains(says);
        await Assert.That(exception.Message).Contains("holidays/ZZ.json");
    }

    [Test]
    [Arguments(""" "year": 2031, "key": "pi-day", "date": "2032-03-15" """, "a date out of its year")]
    [Arguments(""" "year": 2031, "key": "census", "date": "2031-05-18" """, "without its name and its category")]
    [Arguments(""" "year": 2031, "key": "pi-day", "date": "2031-03-15", "category": "party" """, "a category")]
    [Arguments(""" "year": 2031, "key": "", "date": "2031-03-15" """, "has no key")]
    public async Task HolidayCorrectionThatContradictsItsFile_StopsTheMigrator(string correction, string says)
    {
        var files = Files(Header + "ZZ-1\tregion\tNorth\n");
        var rule = Rule("pi-day", "rest", """ "kind": "fixed", "month": 3, "day": 14 """);
        files.Add("holidays/ZZ.json", Holidays(rule, correction));

        var act = async () => await MigrateWithAsync(files);

        var exception = await Assert.That(act).Throws<CatalogueFileException>();
        await Assert.That(exception!.Message).Contains(says);
    }

    [Test]
    public async Task RuleTheOfficialFileSpeaksFor_MustSayTheNameTheFileGivesIt()
    {
        var files = Files(Header + "ZZ-1\tregion\tNorth\n");
        var rule = Rule("pi-day", "rest", """ "kind": "fixed", "month": 3, "day": 14 """);
        files.Add(
            "holidays/ZZ.json",
            Holidays(rule.Replace(""", "matches": ["pi"]""", string.Empty, StringComparison.Ordinal))
        );

        var act = async () => await MigrateWithAsync(files);

        var exception = await Assert.That(act).Throws<CatalogueFileException>();
        await Assert.That(exception!.Message).Contains("says no name the file gives it");
    }

    [Test]
    public async Task MigratorThatRunsAgain_RewritesNoRow()
    {
        const string versions = """
            SELECT (SELECT sum(xmin::text::bigint) FROM geo.divisions)::text || '/'
                || (SELECT sum(xmin::text::bigint) FROM geo.localities)::text || '/'
                || (SELECT sum(xmin::text::bigint) FROM geo.countries)::text || '/'
                || (SELECT sum(xmin::text::bigint) FROM geo.country_currencies)::text
            """;
        await app.MigrateAsync(FrappeApp.RuntimeRole);
        var before = await app.ScalarAsOwnerAsync<string>(versions);

        await app.MigrateAsync(FrappeApp.RuntimeRole);

        await Assert.That(await app.ScalarAsOwnerAsync<string>(versions)).IsEqualTo(before);
    }

    [Test]
    [Arguments("YY-P\tPort\tYY-9\n", "unknown division")]
    [Arguments("YY-P\tPort\tYY-1\tYY-9\n", "unknown government")]
    [Arguments("YY-1\tPort\tYY-1\n", "is the code of a division")]
    [Arguments("XX-P\tPort\tYY-1\n", "does not start with its country")]
    [Arguments("YY-P\tPort\tYY-1\t\tEurope/Paris\n", "time zone its country does not list")]
    [Arguments("YY-P\tPort\tYY-1\nYY-P\tAgain\tYY-1\n", "listed twice")]
    public async Task LocalitiesThatContradictTheirDivisions_StopTheMigrator_AndNothingOfThemIsLoaded(
        string lines,
        string says
    )
    {
        MadeUpFiles files = new(
            new(StringComparer.Ordinal)
            {
                ["countries/YY.json"] = Country,
                ["divisions/YY.tsv"] = Header + "YY-1\tregion\tNowhere\n",
                ["localities/YY.tsv"] = Places + lines,
            }
        );

        var act = async () => await MigrateWithAsync(files);

        var exception = await Assert.That(act).Throws<CatalogueFileException>();
        await Assert.That(exception!.Message).Contains(says);
        await Assert.That(exception.Message).Contains("localities/YY.tsv");
        using var client = app.Http();
        using var response = await client.GetAsync(new Uri("v1/countries/YY", UriKind.Relative));
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    private static string Rule(string key, string category, string date) => $$"""
        {
          "key": "{{key}}", "name": { "en": "holiday" }, "category": "{{category}}", "date": { {{date}} }, "matches": ["pi"]
        }
        """;

    private static string Holidays(string rule, string? correction = null) => $$"""
        {
          "officialTypes": { "national": "rest" },
          "categories": {
            "rest": { "dayOff": true, "name": { "en": "Rest day" } },
            "shop": { "dayOff": false, "name": { "en": "Shopping day" } }
          },
          "communities": {},
          "rules": [{{rule}}],
          "reviewed": [{{(correction is null ? string.Empty : "{" + correction + "}")}}]
        }
        """;

    private static MadeUpFiles Files(string divisions, string country = Country) =>
        new(new(StringComparer.Ordinal) { ["countries/ZZ.json"] = country, ["divisions/ZZ.tsv"] = divisions });

    private async Task PlacesAboveArePlainToSeeAsync()
    {
        // The places above a place are listed from the nearest one, however many levels its country has; and the
        // one that governs it need not be among them.
        var ford = await GetAsync("v1/countries/QQ/localities/QQ-P3");
        await Assert.That(CountryRouteTests.Named(ford.GetProperty("government"))).IsEqualTo("QQ-1-A Alfa (town)");
        await Assert
            .That(CountryRouteTests.Chain(ford))
            .IsEquivalentTo(["QQ-2-B Bravo (town)", "QQ-2 South (region)"], CollectionOrdering.Matching);
        await Assert
            .That(CountryRouteTests.Chain(await GetAsync("v1/countries/QQ/localities/QQ-P1")))
            .IsEquivalentTo(
                ["QQ-1-A-1 Uno (village)", "QQ-1-A Alfa (town)", "QQ-1 North (region)"],
                CollectionOrdering.Matching
            );
        await Assert
            .That(CountryRouteTests.Chain(await GetAsync("v1/countries/QQ/divisions/QQ-1-A-1")))
            .IsEquivalentTo(["QQ-1-A Alfa (town)", "QQ-1 North (region)"], CollectionOrdering.Matching);
        var listed = await GetAsync("v1/countries/QQ/divisions?kind=village");
        await Assert
            .That(CountryRouteTests.Chain(listed.GetProperty("items")[0]))
            .IsEquivalentTo(["QQ-1-A Alfa (town)", "QQ-1 North (region)"], CollectionOrdering.Matching);
    }

    private Task MigrateWithAsync(MadeUpFiles files) =>
        app.MigrateAsync(FrappeApp.RuntimeRole, services => services.AddSingleton<ICatalogueFiles>(files));

    private async Task<IEnumerable<string>> CodesAsync(string route) =>
        CountryRouteTests.Strings((await GetAsync(route)).GetProperty("items"), "code");

    private async Task<JsonElement> GetAsync(string route)
    {
        using var client = app.Http();
        return await client.GetFromJsonAsync<JsonElement>(new Uri(route, UriKind.Relative));
    }
}
