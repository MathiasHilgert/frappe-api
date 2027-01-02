using Frappe.Branches.Infrastructure.Persistence;
using Frappe.Platform.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Frappe.Branches.IntegrationTests.Profiles;

/// <summary>In databases of their own: the one of the session is used by every other test.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerClass)]
public sealed class TagMigrationTests(BranchesApp app)
{
    private const string InTheArray =
        "SELECT string_agg(version || ' ' || array_to_string(tags, ','), '|' ORDER BY version) FROM branches.branch_profiles";

    private const string InTheTable = """
        SELECT string_agg(version || ' ' || array_to_string(ARRAY(
            SELECT tag FROM branches.branch_tags WHERE (branch_id, tenant_id) = (profile.id, profile.tenant_id)
            ORDER BY position), ','), '|' ORDER BY version)
        FROM branches.branch_profiles AS profile
        """;

    /// <summary>Two businesses with tags in another order, a retired one among them, and a branch with none.</summary>
    [Test]
    public async Task TagsOfABranch_GoToTheirTableInTheirOrder_AndBack()
    {
        const string Told = "1 wifi,patio,old|2 patio,wifi|3 ";

        var (moved, back) = await MigrateAsync(
            "branches_before_tags",
            "'{wifi,patio,old}', '{patio,wifi}', '{}'",
            async (migrator, before, address) =>
            {
                await migrator.MigrateAsync();
                var inTheTable = await ScalarAsync(address, InTheTable);
                await migrator.MigrateAsync(before);
                return (inTheTable, await ScalarAsync(address, InTheArray));
            }
        );

        await Assert.That(moved).IsEqualTo(Told);
        await Assert.That(back).IsEqualTo(Told);
    }

    /// <summary>Nothing is lost in silence: whoever migrates finds out, and the tags are where they were.</summary>
    [Test]
    [Arguments("branches_with_an_orphan", "'{wifi,nowhere}'", "fk_branch_tags_tags_tag")]
    [Arguments("branches_with_one_twice", "'{wifi,wifi}'", "pk_branch_tags")]
    public async Task TagThatTheTableCannotHold_StopsTheMigration(string database, string tags, string constraint)
    {
        var (refused, left) = await MigrateAsync(database, tags, async (migrator, _, address) =>
        {
            var refusal = await Assert.That(() => migrator.MigrateAsync()).Throws<Exception>();
            return (
                (refusal?.InnerException as PostgresException)?.ConstraintName,
                await ScalarAsync(address, InTheArray)
            );
        });

        await Assert.That(refused).IsEqualTo(constraint);
        await Assert.That(left).IsEqualTo($"1 {tags.Trim('\'', '{', '}')}");
    }

    private static async Task<string?> ScalarAsync(string address, string sql)
    {
        await using var source = NpgsqlDataSource.Create(address);
        await using var command = source.CreateCommand(sql);
        return (string?)await command.ExecuteScalarAsync();
    }

    private static async Task ExecuteAsync(string address, string sql)
    {
        await using var source = NpgsqlDataSource.Create(address);
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>A database with a branch for each list of tags, as it was before they had a table.</summary>
    private async Task<T> MigrateAsync<T>(
        string database,
        string tags,
        Func<IMigrator, string, string, Task<T>> migrate
    )
    {
        await app.ExecuteAsOwnerAsync($"CREATE DATABASE {database}");
        try
        {
            var address = new NpgsqlConnectionStringBuilder(app.OwnerConnectionString)
            {
                Database = database,
                Pooling = false,
            }.ConnectionString;
            await using var context = ModuleDbContextFactory.Create(typeof(BranchesDbContext), "branches", address);
            var migrator = context.GetService<IMigrator>();
            var before = context
                .Database.GetMigrations()
                .Single(name => name.EndsWith("TagGroupsCheck", StringComparison.Ordinal));
            await migrator.MigrateAsync(before);
            await ExecuteAsync(
                address,
                $$"""
                INSERT INTO branches.branch_types
                SELECT (jsonb_populate_record(NULL::branches.branch_types, (
                    SELECT jsonb_object_agg(column_name, CASE
                        WHEN column_name = 'id' THEN '"stand"'::jsonb WHEN data_type = 'jsonb' THEN '{"en": "Stand"}'
                        WHEN data_type = 'boolean' THEN 'false' WHEN data_type = 'ARRAY' THEN '[]' ELSE '1' END)
                    FROM information_schema.columns WHERE table_schema = 'branches' AND table_name = 'branch_types'))).*;
                INSERT INTO branches.tag_groups (id, name, position, is_retired) VALUES ('space', '{"en": "Space"}', 0, false);
                INSERT INTO branches.tags (id, name, position, tag_group, is_retired)
                SELECT id, '{"en": "x"}', 0, 'space', id = 'old' FROM unnest(ARRAY['wifi', 'patio', 'old']) AS id;
                WITH said AS (
                    SELECT gen_random_uuid() AS id, gen_random_uuid() AS tenant, tags::varchar[] AS tags, n
                    FROM unnest(ARRAY[{{tags}}]) WITH ORDINALITY AS list (tags, n)
                ), branch AS (
                    INSERT INTO branches.branches (id, tenant_id, name, folded_name, type, offers, country, locality_code,
                        is_address_public, currency, created_at, created_by, modified_at, modified_by, version)
                    SELECT id, tenant, 'Palermo', 'palermo' || n, 'stand', '{pickup}', 'AR', 'AR-02000010', true, 'ARS',
                        now(), 'ana', now(), 'ana', 1
                    FROM said
                )
                INSERT INTO branches.branch_profiles (id, tenant_id, language, tags, created_at, created_by, modified_at,
                    modified_by, version)
                SELECT id, tenant, 'es', tags, now(), 'ana', now(), 'ana', n FROM said;
                """
            );
            return await migrate(migrator, before, address);
        }
        finally
        {
            await app.ExecuteAsOwnerAsync($"DROP DATABASE {database} WITH (FORCE)");
        }
    }
}
