using Npgsql;

namespace Frappe.Geo.IntegrationTests;

/// <summary>What PostgreSQL refuses by itself, whoever writes it: here, the owner of the tables.</summary>
[ClassDataSource<GeoApp>(Shared = SharedType.PerTestSession)]
public sealed class CatalogueKeyTests(GeoApp app)
{
    [Test]
    [Arguments(
        "country_currencies (country, currency, is_default) VALUES ('ZK', 'ARS', true), ('ZK', 'USD', true)",
        "ex_country_currencies_one_default"
    )]
    [Arguments(
        "country_time_zones (country, zone, is_default) VALUES ('ZK', 'Etc/UTC', true), ('ZK', 'Etc/GMT+3', true)",
        "ex_country_time_zones_one_default"
    )]
    public async Task SecondDefaultOfACountry_IsRefused(string row, string constraint) =>
        await AssertIsRefusedAsync(row, constraint);

    /// <summary>Every place named here is there: it is only of another country.</summary>
    [Test]
    [Arguments("'AR-14', NULL, NULL", "fk_localities_divisions_division_country")]
    [Arguments("'ZK-1', 'AR-14', NULL", "fk_localities_divisions_government_country")]
    [Arguments("'ZK-1', NULL, 'AR-02000010'", "fk_localities_localities_part_of_country")]
    public async Task LocalityThatHangsFromAnotherCountry_IsRefused(string places, string constraint) =>
        await AssertIsRefusedAsync(
            $"localities (id, country, name, search_name, division, government, part_of, time_zone, is_retired) SELECT 'ZK-P', 'ZK', 'x', 'x', {places}, 'Etc/UTC', true",
            constraint
        );

    [Test]
    public async Task DivisionThatHangsFromAnotherCountry_IsRefused() =>
        await AssertIsRefusedAsync(
            "divisions (id, country, kind, name, search_name, parent, time_zone, is_retired) VALUES ('ZK-2', 'ZK', 'region', 'x', 'x', 'AR-14', 'Etc/UTC', true)",
            "fk_divisions_divisions_parent_country"
        );

    /// <summary>One of another country, and one that is nowhere.</summary>
    [Test]
    [Arguments("AR-14")]
    [Arguments("ZK-9")]
    public async Task HolidayCalendarOfADivisionThatItsCountryDoesNotHave_IsRefused(string division) =>
        await AssertIsRefusedAsync(
            $"holiday_calendars (id, country, division, place, year, status, source, is_retired, version, checked_at, created_at, created_by, modified_at, modified_by) SELECT 'ZK-9/2030', 'ZK', '{division}', '{division}', 2030, 'Provisional', 'x', true, 1, now(), now(), 'x', now(), 'x'",
            "fk_holiday_calendars_divisions_division_country"
        );

    /// <summary>With a country of its own. Whatever happens it fails, so nothing of this stays.</summary>
    private async Task AssertIsRefusedAsync(string row, string constraint)
    {
        var act = () =>
            app.ExecuteAsOwnerAsync(
                $"""
                INSERT INTO geo.countries (id, name, is_retired) VALUES ('ZK', '{"{}"}', true);
                INSERT INTO geo.division_kinds (country, code, name, level, is_retired) VALUES ('ZK', 'region', '{"{}"}', 1, true);
                INSERT INTO geo.divisions (id, country, kind, name, search_name, time_zone, is_retired)
                VALUES ('ZK-1', 'ZK', 'region', 'x', 'x', 'Etc/UTC', true);
                INSERT INTO geo.{row};
                SET CONSTRAINTS ALL IMMEDIATE;
                DO $$ BEGIN RAISE 'Nothing refused it.'; END $$;
                """
            );

        var exception = await Assert.That(act).Throws<PostgresException>();

        await Assert.That(exception!.ConstraintName).IsEqualTo(constraint).Because(exception.MessageText);
    }
}
