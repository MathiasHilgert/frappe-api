using System.Text.Json;
using Frappe.Geo.Contracts;
using Frappe.Platform.Scheduling;

namespace Frappe.Geo.IntegrationTests;

/// <summary>
/// The holiday job against a ministry the tests control. Each test runs in years of its own, so the calendars of one
/// never change those of another.
/// </summary>
[ClassDataSource<GeoApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(GeoApp.Holidays)]
public sealed class HolidayJobTests(GeoApp app)
{
    private const string Job = "geo.refresh_holidays";
    private const string Added = "frappe.geo.holiday.added.v1";
    private const string Moved = "frappe.geo.holiday.moved.v1";
    private const string Removed = "frappe.geo.holiday.removed.v1";

    [Test]
    public async Task OfficialYears_ComeFromTheMinistry_AndAYearItHasNotPublished_FromTheRulesOfTheLaw()
    {
        var tick = new DateTimeOffset(2025, 12, 1, 3, 0, 0, TimeSpan.Zero);
        app.Ministry.Publish(2025, MinistryServer.Real(2025));
        var beforeTheFile = await RunAsync(tick);
        var provisional = await GetAsync("v1/countries/AR/holidays?from=2026-01-01&to=2026-12-31");

        // The year the law foresaw becomes the year the ministry published, without tripping the guard.
        app.Ministry.Publish(2026, MinistryServer.Real(2026));
        var outcome = await RunAsync(tick.AddHours(1));

        await Assert.That(beforeTheFile).IsEqualTo(JobOutcome.Completed);
        await Assert.That(Status(provisional, 2026)).IsEqualTo("provisional");
        await Assert.That(Holiday(provisional, "guemes").GetProperty("isProvisional").GetBoolean()).IsTrue();
        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        var june = await GetAsync("v1/countries/AR/holidays?from=2027-06-01&to=2027-06-30");
        var guemes = Holiday(june, "guemes");
        await Assert.That(guemes.GetProperty("date").GetString()).IsEqualTo("2027-06-21");
        await Assert.That(guemes.GetProperty("place").GetProperty("code").GetString()).IsEqualTo("AR");
        await Assert.That(guemes.GetProperty("place").GetProperty("name").GetString()).IsEqualTo("Argentina");
        await Assert.That(KindOfPlace(guemes)).IsEqualTo("country");
        await Assert.That(Places(june.GetProperty("calendars"))).IsEquivalentTo(["AR"]);
        await Assert.That(guemes.GetProperty("originalDate").GetString()).IsEqualTo("2027-06-17");
        await Assert.That(guemes.GetProperty("isProvisional").GetBoolean()).IsTrue();
        await Assert.That(Status(june, 2027)).IsEqualTo("provisional");

        var year = await GetAsync("v1/countries/AR/holidays?from=2026-01-01&to=2026-12-31");
        await Assert.That(Status(year, 2026)).IsEqualTo("official");
        var keys = Strings(year.GetProperty("holidays"), "key");
        await Assert.That(keys).Contains("cultural-diversity");
        await Assert.That(keys).Contains("passover-first-1");
        await Assert.That(keys).Contains("tourism-03-23");
        await Assert.That(keys).Contains("mothers-day");
        // Every line of the real file found its rule, but for the days only a decree knows.
        await Assert
            .That(keys.Where(key => key.StartsWith("holiday-", StringComparison.Ordinal)))
            .IsEquivalentTo(["holiday-11-09"]);
        var guemes2026 = Holiday(year, "guemes");
        await Assert.That(guemes2026.GetProperty("date").GetString()).IsEqualTo("2026-06-15");
        await Assert.That(guemes2026.GetProperty("isDayOff").GetBoolean()).IsTrue();
        await Assert.That(guemes2026.GetProperty("isCommercial").GetBoolean()).IsFalse();
        await Assert.That(Holiday(year, "mothers-day").GetProperty("isDayOff").GetBoolean()).IsFalse();
        await Assert.That(Holiday(year, "mothers-day").GetProperty("isCommercial").GetBoolean()).IsTrue();
        await Assert
            .That(Holiday(year, "yom-kippur").GetProperty("community").GetProperty("code").GetString())
            .IsEqualTo("jewish");
        await Assert.That(guemes2026.GetProperty("isProvisional").GetBoolean()).IsFalse();
        await Assert
            .That(await EventsAsync(Added, "2026") - await EventsAsync(Removed, "2026"))
            .IsEqualTo(year.GetProperty("holidays").GetArrayLength());
    }

    /// <summary>
    /// The names are in every language a business writes in, and not only in those the system speaks.
    /// </summary>
    [Test]
    [Arguments("es", "Navidad", "Feriado")]
    [Arguments("fr", "Noël", "Jour férié")]
    [Arguments("pt-BR", "Natal", "Feriado")]
    [Arguments("ja", "Christmas Day", "Public holiday")]
    public async Task Holiday_IsNamedInTheLanguageOfWhoeverReads(string language, string name, string category)
    {
        await RunAsync(new DateTimeOffset(2095, 1, 1, 3, 0, 0, TimeSpan.Zero));
        using var client = app.Http();
        client.DefaultRequestHeaders.Add("Accept-Language", language);

        using var response = await client.GetAsync(
            new Uri("v1/countries/AR/holidays?from=2095-12-25&to=2095-12-25", UriKind.Relative)
        );
        var christmas = Holiday(await response.Content.ReadFromJsonAsync<JsonElement>(), "christmas");

        await Assert.That(christmas.GetProperty("name").GetString()).IsEqualTo(name);
        await Assert.That(christmas.GetProperty("category").GetProperty("name").GetString()).IsEqualTo(category);
        await Assert
            .That(response.Content.Headers.ContentLanguage)
            .IsEquivalentTo([string.Equals(language, "ja", StringComparison.Ordinal) ? "en" : language]);
    }

    /// <summary>
    /// Another module follows the holidays of all its places: what the country keeps is there once, and each place says
    /// which calendars are its own. It costs three statements for one place or for many, and one when the calendars are
    /// known.
    /// </summary>
    [Test]
    public async Task HolidaysOfManyPlaces_ComeAtOnce()
    {
        await RunAsync(new DateTimeOffset(2075, 1, 1, 3, 0, 0, TimeSpan.Zero));
        var (first, last) = (new DateOnly(2075, 1, 1), new DateOnly(2075, 12, 31));
        using var recorder = new StatementRecorder();

        var one = await FacadeTests.AskAsync(app, (geo, token) =>
            geo.ListHolidaysOfLocalitiesAsync(["ar-02000010"], first, last, token)
        );
        var ofOne = OfGeo(recorder);
        var many = await FacadeTests.AskAsync(app, (geo, token) =>
            geo.ListHolidaysOfLocalitiesAsync(
                ["AR-02000010", "AR-14014010", "AR-66028050", "AR-66028050"],
                first,
                last,
                token
            )
        );
        var ofMany = OfGeo(recorder);
        var known = await FacadeTests.AskAsync(app, (geo, token) =>
            geo.ListHolidaysOfCalendarsAsync(["AR-66", "nowhere"], first, last, token)
        );
        var ofCalendars = OfGeo(recorder);

        await Assert.That((ofOne, ofMany, ofCalendars)).IsEqualTo((3, 3, 1));
        await Assert.That(many.Value.Holidays.Count(holiday => holiday.Key is "christmas")).IsEqualTo(1);
        await Assert.That(many.Value.Holidays.Select(holiday => holiday.Date)).IsInOrder();
        await Assert
            .That(many.Value.Localities.Select(place => $"{place.Locality}: {string.Join(' ', place.Calendars)}"))
            .IsEquivalentTo([
                "AR-02000010: AR AR-02",
                "AR-14014010: AR AR-14 AR-140077",
                "AR-66028050: AR AR-66 AR-660063",
            ]);
        await Assert
            .That(many.Value.Loaded)
            .IsEquivalentTo([new GeoCalendar("AR", 2075), new GeoCalendar("AR-66", 2075)]);
        await Assert.That(one.Value.Holidays.Any(holiday => holiday.Calendar is "AR-66")).IsFalse();
        await Assert
            .That(known.Value.Select(holiday => holiday.Calendar).Distinct(StringComparer.Ordinal).Single())
            .IsEqualTo("AR-66");
        var mothers = one.Value.Holidays.Single(holiday => holiday.Key is "mothers-day");
        await Assert.That((mothers.IsDayOff, mothers.IsCommercial, mothers.Community)).IsEqualTo((false, true, null));

        static int OfGeo(StatementRecorder recorder)
        {
            var asked = recorder.Statements.Count(one => one.Text.Contains("geo.", StringComparison.Ordinal));
            recorder.Clear();
            return asked;
        }
    }

    [Test]
    public async Task HolidaysOfPlaces_AreOfAYearAtMost_AndOfPlacesThatExist()
    {
        var (first, last) = (new DateOnly(2075, 1, 1), new DateOnly(2075, 12, 31));
        string[] tooMany = [.. Enumerable.Range(0, IGeoFacade.MaxPlacesOfHolidays + 1).Select(n => $"AR-{n}")];

        var nobody = await FacadeTests.AskAsync(app, (geo, token) =>
            geo.ListHolidaysOfLocalitiesAsync(["AR-02000010", "AR-99999999"], first, last, token)
        );
        var none = await FacadeTests.AskAsync(app, (geo, token) =>
            geo.ListHolidaysOfLocalitiesAsync([], first, last, token)
        );
        var many = await FacadeTests.AskAsync(app, (geo, token) =>
            geo.ListHolidaysOfLocalitiesAsync(tooMany, first, last, token)
        );
        var manyCalendars = await FacadeTests.AskAsync(app, (geo, token) =>
            geo.ListHolidaysOfCalendarsAsync(tooMany, first, last, token)
        );
        var longer = await FacadeTests.AskAsync(app, (geo, token) =>
            geo.ListHolidaysOfLocalitiesAsync(["AR-02000010"], first, first.AddDays(366), token)
        );
        var backwards = await FacadeTests.AskAsync(app, (geo, token) =>
            geo.ListHolidaysOfCalendarsAsync(["AR"], last, first, token)
        );

        await Assert.That(nobody.Error.Kind).IsEqualTo(ErrorKind.NotFound);
        await Assert.That(none.Value.Holidays).IsEmpty();
        await Assert.That(many.Error.Code).IsEqualTo("geo.holidays.too_many_places");
        await Assert.That(manyCalendars.Error.Code).IsEqualTo("geo.holidays.too_many_places");
        await Assert.That(longer.Error.Code).IsEqualTo("geo.holidays.span_invalid");
        await Assert.That(backwards.Error.Code).IsEqualTo("geo.holidays.span_invalid");
    }

    [Test]
    public async Task HolidayAnotherModuleAsksFor_NamesThePlaceItIsOf()
    {
        await RunAsync(new DateTimeOffset(2085, 1, 1, 3, 0, 0, TimeSpan.Zero));

        var found = await FacadeTests.AskAsync(app, (geo, token) =>
            geo.ListHolidaysAsync("AR", null, null, new(2085, 1, 1), new(2085, 12, 31), token)
        );

        var christmas = found.Value.Holidays.Single(holiday =>
            string.Equals(holiday.Key, "christmas", StringComparison.Ordinal)
        );
        await Assert.That(christmas.Place).IsEqualTo(new GeoPlaceReference("AR", "Argentina", "country"));
        await Assert.That(christmas.Date).IsEqualTo(new DateOnly(2085, 12, 25));
        await Assert.That((christmas.IsDayOff, christmas.IsCommercial)).IsEqualTo((true, false));
        await Assert
            .That(
                found
                    .Value.Holidays.Where(holiday => holiday.IsCommercial)
                    .Select(holiday => holiday.Category)
                    .Distinct(StringComparer.Ordinal)
            )
            .IsEquivalentTo(["commercial"]);
        await Assert.That((christmas.Category, christmas.Community)).IsEqualTo(("holiday", (string?)null));
        await Assert.That(found.Value.Missing).IsEmpty();

        // Another module gets the codes, and not the names a person reads.
        var kippur = found.Value.Holidays.Single(holiday =>
            string.Equals(holiday.Key, "yom-kippur", StringComparison.Ordinal)
        );
        await Assert.That((kippur.Category, kippur.Community)).IsEqualTo(("non-working", "jewish"));
    }

    [Test]
    public async Task ProvinceAndCapital_HaveTheCalendarOfTheirOwnLaw_AndAPlaceWithNone_IsDeclared()
    {
        var outcome = await RunAsync(new DateTimeOffset(1946, 1, 1, 3, 0, 0, TimeSpan.Zero));

        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        var salta = await GetAsync("v1/countries/AR/holidays?from=1946-01-01&to=1946-12-31&division=AR-66");
        var battle = Holiday(salta, "battle-of-salta");
        await Assert.That(battle.GetProperty("place").GetProperty("code").GetString()).IsEqualTo("AR-66");
        await Assert.That(battle.GetProperty("place").GetProperty("name").GetString()).IsEqualTo("Salta");
        await Assert.That(KindOfPlace(battle)).IsEqualTo("province");
        await Assert.That(battle.GetProperty("date").GetString()).IsEqualTo("1946-02-20");
        await Assert.That(battle.GetProperty("isDayOff").GetBoolean()).IsTrue();
        await Assert.That(battle.GetProperty("isProvisional").GetBoolean()).IsFalse();
        await Assert.That(Holiday(salta, "milagro-first-day").GetProperty("isDayOff").GetBoolean()).IsFalse();
        await Assert.That(Strings(salta.GetProperty("holidays"), "key")).Contains("christmas");
        await Assert.That(salta.GetProperty("missing").GetArrayLength()).IsEqualTo(0);

        // 17 June 1948 is a Thursday: the national day moves to the Monday after, the provincial one stays.
        var june = await GetAsync("v1/countries/AR/holidays?from=1948-06-01&to=1948-06-30&division=AR-66");
        await Assert.That(Holiday(june, "guemes-salta").GetProperty("date").GetString()).IsEqualTo("1948-06-17");
        await Assert.That(Holiday(june, "guemes").GetProperty("date").GetString()).IsEqualTo("1948-06-21");

        // A locality of the city of Santa Fe: its city has a day by law, its province has none that could be sourced.
        var santaFe = await GetAsync("v1/countries/AR/holidays?from=1946-01-01&to=1946-12-31&locality=AR-82063170");
        var founding = Holiday(santaFe, "santa-fe-city-foundation");
        await Assert.That(founding.GetProperty("place").GetProperty("code").GetString()).IsEqualTo("AR-820147");
        await Assert.That(KindOfPlace(founding)).IsEqualTo("municipality");
        await Assert.That(founding.GetProperty("isDayOff").GetBoolean()).IsFalse();
        await Assert
            .That(Places(santaFe.GetProperty("missing")).Distinct(StringComparer.Ordinal))
            .IsEquivalentTo(["AR-82"]);

        // 27 June 1948 is a Sunday: the state workers of Tierra del Fuego keep it on the Monday.
        var fuego = await GetAsync("v1/countries/AR/holidays?from=1948-06-01&to=1948-06-30&division=AR-94");
        var workers = Holiday(fuego, "state-worker-day-tierra-del-fuego");
        await Assert.That(workers.GetProperty("date").GetString()).IsEqualTo("1948-06-28");
        await Assert.That(workers.GetProperty("originalDate").GetString()).IsEqualTo("1948-06-27");

        var country = await GetAsync("v1/countries/AR/holidays?from=1946-01-01&to=1946-12-31");
        await Assert.That(Strings(country.GetProperty("holidays"), "key")).DoesNotContain("battle-of-salta");
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM geo.outbox_messages WHERE subject = '{Added}' AND aggregate_id = 'AR-66/1946'"
                )
            )
            .IsEqualTo(5);
        await Assert
            .That(Strings(salta.GetProperty("calendars"), "status"))
            .IsEquivalentTo(["provisional", "reviewed"]);

        // A division has no source that could go silent: a later run changes nothing, announces nothing and completes.
        var announced = await app.ScalarAsOwnerAsync<long>("SELECT count(*) FROM geo.outbox_messages");
        var later = await RunAsync(new DateTimeOffset(1946, 1, 9, 3, 0, 0, TimeSpan.Zero));
        await Assert.That(later).IsEqualTo(JobOutcome.Completed);
        await Assert
            .That(await app.ScalarAsOwnerAsync<long>("SELECT count(*) FROM geo.outbox_messages"))
            .IsEqualTo(announced);
    }

    [Test]
    public async Task RunThatChangesNothing_PublishesNothing_AndAnUnchangedFileIsNotDownloadedAgain()
    {
        app.Ministry.Publish(2036, Shifted(2036));
        var tick = new DateTimeOffset(2035, 1, 1, 3, 0, 0, TimeSpan.Zero);
        await RunAsync(tick);
        var events = await EventsAsync("%", "2035", "2036", "2037");
        var unchanged = app.Ministry.NotModified;

        var outcome = await RunAsync(tick.AddHours(1));

        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        await Assert.That(events).IsGreaterThan(0);
        await Assert.That(await EventsAsync("%", "2035", "2036", "2037")).IsEqualTo(events);
        await Assert.That(app.Ministry.NotModified).IsEqualTo(unchanged + 1);

        // The copy it kept was compared again: an answer it could not use would have left the old check time.
        var year = await GetAsync("v1/countries/AR/holidays?from=2036-01-01&to=2036-12-31");
        await Assert.That(Status(year, 2036)).IsEqualTo("official");
        await Assert
            .That(year.GetProperty("calendars")[0].GetProperty("checkedAt").GetDateTimeOffset())
            .IsEqualTo(tick.AddHours(1));
    }

    [Test]
    public async Task DecreeThatMovesAHoliday_IsAnnouncedAsMoved_UnderTheSameKey()
    {
        app.Ministry.Publish(2046, Shifted(2046));
        var tick = new DateTimeOffset(2045, 1, 1, 3, 0, 0, TimeSpan.Zero);
        await RunAsync(tick);
        var before = Holiday(await GetAsync("v1/countries/AR/holidays?from=2046-01-01&to=2046-12-31"), "christmas");

        app.Ministry.Publish(2046, Shifted(2046).Replace("2046-12-25", "2046-12-24", StringComparison.Ordinal));
        var outcome = await RunAsync(tick.AddHours(1));

        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        var after = Holiday(await GetAsync("v1/countries/AR/holidays?from=2046-01-01&to=2046-12-31"), "christmas");
        await Assert.That(before.GetProperty("date").GetString()).IsEqualTo("2046-12-25");
        await Assert.That(after.GetProperty("date").GetString()).IsEqualTo("2046-12-24");
        await Assert.That(await EventsAsync(Moved, "2046")).IsEqualTo(1);
    }

    [Test]
    public async Task HolidayTheFileNoLongerNames_IsAnnouncedAsRemoved_AndTheDayItLeavesAsAdded()
    {
        app.Ministry.Publish(1986, Shifted(1986));
        var tick = new DateTimeOffset(1985, 1, 1, 3, 0, 0, TimeSpan.Zero);
        await RunAsync(tick);
        var added = await EventsAsync(Added, "1986");

        app.Ministry.Publish(1986, Shifted(1986).Replace("\"Navidad\"", "\"Asueto\"", StringComparison.Ordinal));
        var outcome = await RunAsync(tick.AddHours(1));

        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        var keys = Strings(
            (await GetAsync("v1/countries/AR/holidays?from=1986-12-01&to=1986-12-31")).GetProperty("holidays"),
            "key"
        );
        await Assert.That(keys).DoesNotContain("christmas");
        await Assert.That(keys).Contains("holiday-12-25");
        await Assert.That(await EventsAsync(Removed, "1986")).IsEqualTo(1);
        await Assert.That(await EventsAsync(Added, "1986")).IsEqualTo(added + 1);
    }

    [Test]
    public async Task SourceSilentForTwoDays_FailsTheRun_AndTheYearKeepsFollowingTheLaw()
    {
        app.Ministry.Down(1976);
        var tick = new DateTimeOffset(1975, 1, 1, 3, 0, 0, TimeSpan.Zero);

        var first = await RunAsync(tick);
        var nextDay = await RunAsync(tick.AddDays(1));
        var third = await RunAsync(tick.AddDays(2).AddHours(1));

        await Assert.That(first).IsEqualTo(JobOutcome.Completed);
        await Assert.That(nextDay).IsEqualTo(JobOutcome.Completed);
        await Assert.That(third).IsEqualTo(JobOutcome.Failed);
        var year = await GetAsync("v1/countries/AR/holidays?from=1976-01-01&to=1976-12-31");
        await Assert.That(Status(year, 1976)).IsEqualTo("provisional");
        await Assert
            .That(year.GetProperty("calendars")[0].GetProperty("checkedAt").GetDateTimeOffset())
            .IsEqualTo(tick.AddDays(2).AddHours(1));
    }

    [Test]
    public async Task FileThatTakesMostHolidaysAway_ChangesNothing_AndFailsTheRun()
    {
        var tick = new DateTimeOffset(2055, 1, 1, 3, 0, 0, TimeSpan.Zero);
        await RunAsync(tick);
        var before = await GetAsync("v1/countries/AR/holidays?from=2056-01-01&to=2056-12-31");

        app.Ministry.Publish(2056, OnlyNewYear(2056));
        var outcome = await RunAsync(tick.AddHours(1));

        await Assert.That(outcome).IsEqualTo(JobOutcome.Failed);
        var after = await GetAsync("v1/countries/AR/holidays?from=2056-01-01&to=2056-12-31");
        await Assert.That(after.GetRawText()).IsEqualTo(before.GetRawText());
        await Assert.That(Status(after, 2056)).IsEqualTo("provisional");
    }

    [Test]
    public async Task FileOfAnotherYear_IsNotUsed_AndFailsTheRun()
    {
        app.Ministry.Publish(2066, MinistryServer.Real(2026));

        var outcome = await RunAsync(new DateTimeOffset(2065, 1, 1, 3, 0, 0, TimeSpan.Zero));

        await Assert.That(outcome).IsEqualTo(JobOutcome.Failed);
        var year = await GetAsync("v1/countries/AR/holidays?from=2066-01-01&to=2066-12-31");
        await Assert.That(year.GetProperty("missing").GetArrayLength()).IsEqualTo(1);
        await Assert
            .That(Status(await GetAsync("v1/countries/AR/holidays?from=2065-01-01&to=2065-12-31"), 2065))
            .IsEqualTo("provisional");
    }

    [Test]
    [Arguments(2016, System.Net.HttpStatusCode.InternalServerError)]
    [Arguments(2006, System.Net.HttpStatusCode.Found)]
    public async Task MinistryThatIsDown_LeavesTheYearAsItWas_AndTheRunGoesOn(
        int year,
        System.Net.HttpStatusCode answer
    )
    {
        app.Ministry.Answer(year, answer);

        var outcome = await RunAsync(new DateTimeOffset(year - 1, 6, 1, 3, 0, 0, TimeSpan.Zero));

        // A year that never was official follows the law meanwhile; nothing is taken from a source that is down.
        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        var down = await GetAsync($"v1/countries/AR/holidays?from={year}-01-01&to={year}-12-31");
        await Assert.That(Status(down, year)).IsEqualTo("provisional");
        await Assert.That(down.GetProperty("calendars")[0].GetProperty("source").GetString()).IsEqualTo("rules");
        await Assert
            .That(
                Status(await GetAsync($"v1/countries/AR/holidays?from={year + 1}-01-01&to={year + 1}-12-31"), year + 1)
            )
            .IsEqualTo("provisional");
    }

    [Test]
    [Timeout(60_000)]
    public async Task MinistryThatOpensAFileAndNeverSendsIt_IsGivenUp_AndTheRunGoesOn(
        CancellationToken cancellationToken
    )
    {
        app.Ministry.Stall(1926);

        var outcome = await RunAsync(new DateTimeOffset(1925, 6, 1, 3, 0, 0, TimeSpan.Zero))
            .WaitAsync(cancellationToken);

        // The headers arrived in time; without a limit on the whole download the job would wait on the body for ever.
        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        var stalled = await GetAsync("v1/countries/AR/holidays?from=1926-01-01&to=1926-12-31");
        await Assert.That(Status(stalled, 1926)).IsEqualTo("provisional");
        await Assert.That(stalled.GetProperty("calendars")[0].GetProperty("source").GetString()).IsEqualTo("rules");
        await Assert
            .That(Status(await GetAsync("v1/countries/AR/holidays?from=1927-01-01&to=1927-12-31"), 1927))
            .IsEqualTo("provisional");
    }

    [Test]
    [Arguments(1996, "shape")]
    [Arguments(1966, "list")]
    [Arguments(1956, "size")]
    [Arguments(1936, "language")]
    public async Task AnswerThatIsNotAHolidayFile_IsNotUsed_AndFailsTheRun(int year, string answer)
    {
        app.Ministry.Publish(
            year,
            answer switch
            {
                "shape" => """{ "temporalCoverage": "1996", "mainEntity": 3 }""",
                "list" => "[1, 2, 3]",
                "language" => Shifted(year).Replace("\"inLanguage\": \"es\",", string.Empty, StringComparison.Ordinal),
                _ => new string(' ', 1024 * 1024) + "{}",
            }
        );

        var outcome = await RunAsync(new DateTimeOffset(year - 1, 1, 1, 3, 0, 0, TimeSpan.Zero));

        await Assert.That(outcome).IsEqualTo(JobOutcome.Failed);
        var stays = await GetAsync($"v1/countries/AR/holidays?from={year}-01-01&to={year}-12-31");
        await Assert.That(stays.GetProperty("missing")[0].GetProperty("year").GetInt32()).IsEqualTo(year);
        await Assert
            .That(
                Status(await GetAsync($"v1/countries/AR/holidays?from={year + 1}-01-01&to={year + 1}-12-31"), year + 1)
            )
            .IsEqualTo("provisional");
    }

    internal static string? KindOfPlace(JsonElement holiday) =>
        holiday.GetProperty("place").GetProperty("kind").GetProperty("code").GetString();

    internal static string Status(JsonElement list, int year) =>
        list.GetProperty("calendars")
            .EnumerateArray()
            .Single(calendar => calendar.GetProperty("year").GetInt32() == year)
            .GetProperty("status")
            .GetString()!;

    internal static JsonElement Holiday(JsonElement list, string key) =>
        list.GetProperty("holidays")
            .EnumerateArray()
            .Single(holiday => string.Equals(holiday.GetProperty("key").GetString(), key, StringComparison.Ordinal));

    internal static string[] Strings(JsonElement items, string property) =>
        [.. items.EnumerateArray().Select(item => item.GetProperty(property).GetString()!)];

    /// <summary>The codes of the places a list of holidays, calendars or gaps names.</summary>
    internal static string[] Places(JsonElement items) =>
        [.. items.EnumerateArray().Select(item => item.GetProperty("place").GetProperty("code").GetString()!)];

    // The real file of 2026, moved whole to another year; only what the tests read of it has to make sense.
    private static string Shifted(int year) =>
        MinistryServer
            .Real(2026)
            .Replace("\"2026-", $"\"{year}-", StringComparison.Ordinal)
            .Replace("\"temporalCoverage\": \"2026\"", $"\"temporalCoverage\": \"{year}\"", StringComparison.Ordinal);

    private static string OnlyNewYear(int year) => $$"""
        {
          "temporalCoverage": "{{year}}",
          "mainEntity": { "itemListElement": [
            { "item": { "name": "Año Nuevo", "startDate": "{{year}}-01-01",
              "additionalProperty": { "name": "tipo", "value": "inamovible" } } }
          ] }
        }
        """;

    private async Task<JobOutcome> RunAsync(DateTimeOffset tick) =>
        await app.Launcher.RunAsync(Job, tick, CancellationToken.None);

    private async Task<JsonElement> GetAsync(string route)
    {
        using var client = app.Http();
        return await client.GetFromJsonAsync<JsonElement>(new Uri(route, UriKind.Relative));
    }

    private async Task<long> EventsAsync(string subject, params string[] years)
    {
        var ids = string.Join(", ", years.Select(year => $"'AR/{year}'"));
        return await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM geo.outbox_messages WHERE subject LIKE '{subject}' AND aggregate_id IN ({ids})"
        );
    }
}
