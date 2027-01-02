using Frappe.Geo.Infrastructure.Persistence;
using Frappe.Platform.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Frappe.Geo.IntegrationTests;

/// <summary>In a database of its own: the one of the session is used by every other test.</summary>
[ClassDataSource<GeoApp>(Shared = SharedType.PerClass)]
public sealed class CatalogueKeyMigrationTests(GeoApp app)
{
    private const string Database = "geo_before_the_keys";

    private const string Told =
        "ZK-1 ZK-2|ZK-1 ZK-P|ZK-1 ZK-Q|ZK-2|ZK-1|ZK-P Etc/GMT+3|f Etc/UTC|t ARS|t USD|f ZK/2030 ZK-2/2030|ZK-2";

    private const string Keys = """
        SELECT string_agg(concat_ws(' ', conrelid::regclass, conname, pg_get_constraintdef(oid), convalidated), E'\n'
            ORDER BY conrelid::regclass::text, conname)
        FROM pg_constraint WHERE connamespace = 'geo'::regnamespace AND contype <> 'n'
        """;

    private const string Indexes =
        "SELECT string_agg(indexdef, E'\n' ORDER BY indexname) FROM pg_indexes WHERE schemaname = 'geo'";

    private const string Places = """
        SELECT concat_ws(' ',
            (SELECT string_agg(concat_ws('|', id, parent), ' ' ORDER BY id) FROM geo.divisions),
            (SELECT string_agg(concat_ws('|', id, division, government, part_of), ' ' ORDER BY id) FROM geo.localities),
            (SELECT string_agg(concat_ws('|', zone, is_default), ' ' ORDER BY zone) FROM geo.country_time_zones),
            (SELECT string_agg(concat_ws('|', currency, is_default), ' ' ORDER BY currency) FROM geo.country_currencies),
            (SELECT string_agg(concat_ws('|', id, division), ' ' ORDER BY place) FROM geo.holiday_calendars))
        """;

    [Test]
    public async Task Keys_AreAddedOverTheRowsThereAre_AndGoBackAsTheyWere()
    {
        await app.ExecuteAsOwnerAsync($"CREATE DATABASE {Database}");
        try
        {
            var address = new NpgsqlConnectionStringBuilder(app.OwnerConnectionString)
            {
                Database = Database,
                Pooling = false,
            }.ConnectionString;
            await using var context = ModuleDbContextFactory.Create(typeof(GeoDbContext), "geo", address);
            var migrator = context.GetService<IMigrator>();
            var before = context
                .Database.GetMigrations()
                .Single(name => name.EndsWith("CommercialDates", StringComparison.Ordinal));
            await migrator.MigrateAsync(before);
            await ScalarAsync(
                address,
                """
                INSERT INTO geo.countries (id, name, is_retired) VALUES ('ZK', '{}', false);
                INSERT INTO geo.currencies (id, name, decimals, is_retired) VALUES ('ARS', '{}', 2, false), ('USD', '{}', 2, false);
                INSERT INTO geo.country_currencies (country, currency, is_default)
                VALUES ('ZK', 'ARS', true), ('ZK', 'USD', false);
                INSERT INTO geo.country_time_zones (country, zone, is_default)
                VALUES ('ZK', 'Etc/UTC', true), ('ZK', 'Etc/GMT+3', false);
                INSERT INTO geo.division_kinds (country, code, name, level, is_retired) VALUES ('ZK', 'region', '{}', 1, false);
                INSERT INTO geo.divisions (id, country, kind, name, search_name, parent, time_zone, is_retired)
                VALUES ('ZK-1', 'ZK', 'region', 'x', 'x', NULL, 'Etc/UTC', false),
                    ('ZK-2', 'ZK', 'region', 'x', 'x', 'ZK-1', 'Etc/UTC', true);
                INSERT INTO geo.localities (id, country, name, search_name, division, government, part_of, time_zone, is_retired)
                VALUES ('ZK-P', 'ZK', 'x', 'x', 'ZK-1', NULL, NULL, 'Etc/UTC', false),
                    ('ZK-Q', 'ZK', 'x', 'x', 'ZK-2', 'ZK-1', 'ZK-P', 'Etc/UTC', true);
                INSERT INTO geo.holiday_calendars (id, country, division, place, year, status, source, is_retired, version,
                    checked_at, created_at, created_by, modified_at, modified_by)
                SELECT concat(place, '/2030'), 'ZK', division, place, 2030, 'Provisional', 'x', false, 1,
                    now(), now(), 'x', now(), 'x'
                FROM (VALUES ('ZK', NULL), ('ZK-2', 'ZK-2')) AS one (place, division);
                """
            );
            var (keys, indexes) = (await ScalarAsync(address, Keys), await ScalarAsync(address, Indexes));

            await migrator.MigrateAsync();
            var added = await ScalarAsync(address, Keys);
            var places = await ScalarAsync(address, Places);
            await migrator.MigrateAsync(before);

            await Assert.That(added).IsNotEqualTo(keys);
            await Assert.That(added!).DoesNotContain("NOT VALID");
            await Assert.That(added!).DoesNotContain("REFERENCES geo.divisions(id) ");
            await Assert.That(added!).DoesNotContain("REFERENCES geo.localities(id) ");
            await Assert.That(places).IsEqualTo(Told);
            await Assert.That(await ScalarAsync(address, Keys)).IsEqualTo(keys);
            await Assert.That(await ScalarAsync(address, Indexes)).IsEqualTo(indexes);
            await Assert.That(await ScalarAsync(address, Places)).IsEqualTo(places);
        }
        finally
        {
            await app.ExecuteAsOwnerAsync($"DROP DATABASE {Database} WITH (FORCE)");
        }
    }

    private static async Task<string?> ScalarAsync(string address, string sql)
    {
        await using var source = NpgsqlDataSource.Create(address);
        await using var command = source.CreateCommand(sql);
        return (string?)await command.ExecuteScalarAsync();
    }
}
