using Frappe.Branches.Infrastructure.Persistence;
using Frappe.Platform.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Frappe.Branches.IntegrationTests.Options;

/// <summary>In a database of its own: the one of the session is used by every other test.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerClass)]
public sealed class TagGroupMigrationTests(BranchesApp app)
{
    private const string Database = "branches_before_the_groups";

    private const string Named =
        "ashtrays|smoking|{\"en\": \"Smoking\"} patio|space|{\"en\": \"Space\"} terrace|space|{\"en\": \"Space\"} wifi|comforts|{\"en\": \"Comforts\"}";

    private const string Shape = """
        SELECT concat_ws(E'\n',
            (SELECT string_agg(concat_ws(' ', conname, pg_get_constraintdef(oid), convalidated), E'\n' ORDER BY conname)
                FROM pg_constraint WHERE conrelid = 'branches.tags'::regclass AND contype <> 'n'),
            (SELECT string_agg(indexdef, E'\n' ORDER BY indexname) FROM pg_indexes
                WHERE schemaname = 'branches' AND tablename = 'tags'),
            (SELECT string_agg(concat_ws(' ', column_name, data_type, is_nullable, column_default), E'\n' ORDER BY column_name)
                FROM information_schema.columns WHERE table_schema = 'branches' AND table_name = 'tags'))
        """;

    /// <summary>
    /// A tag that left the file before its group had a name has an empty one: the group is called as those on offer say.
    /// </summary>
    [Test]
    public async Task NameOfEachGroup_IsWrittenOnce_AndGoesBackToEveryTag()
    {
        await app.ExecuteAsOwnerAsync($"CREATE DATABASE {Database}");
        try
        {
            var address = new NpgsqlConnectionStringBuilder(app.OwnerConnectionString)
            {
                Database = Database,
                Pooling = false,
            }.ConnectionString;
            await using var context = ModuleDbContextFactory.Create(typeof(BranchesDbContext), "branches", address);
            var migrator = context.GetService<IMigrator>();
            var before = context
                .Database.GetMigrations()
                .Single(name => name.EndsWith("BranchProfiles", StringComparison.Ordinal));
            await migrator.MigrateAsync(before);
            await ScalarAsync(
                address,
                """
                INSERT INTO branches.tags (id, name, position, tag_group, group_name, is_retired) VALUES
                    ('patio', '{}', 0, 'space', '{"en": ""}', true),
                    ('terrace', '{}', 1, 'space', '{"en": "Space"}', false),
                    ('wifi', '{}', 2, 'comforts', '{"en": "Comforts"}', false),
                    ('ashtrays', '{}', 3, 'smoking', '{"en": "Smoking"}', true)
                """
            );
            var shape = await ScalarAsync(address, Shape);

            await migrator.MigrateAsync();
            var groups = await ScalarAsync(
                address,
                "SELECT string_agg(concat_ws('|', id, position, is_retired), ' ' ORDER BY position) FROM branches.tag_groups"
            );
            var named = await ScalarAsync(
                address,
                """
                SELECT string_agg(concat_ws('|', tag.id, tag.tag_group, one.name), ' ' ORDER BY tag.id)
                FROM branches.tags AS tag JOIN branches.tag_groups AS one ON one.id = tag.tag_group
                """
            );
            await migrator.MigrateAsync(before);
            var back = await ScalarAsync(
                address,
                "SELECT string_agg(concat_ws('|', id, tag_group, group_name), ' ' ORDER BY id) FROM branches.tags"
            );

            await Assert.That(groups).IsEqualTo("space|0|f comforts|1|f smoking|2|t");
            await Assert.That(named).IsEqualTo(Named);
            await Assert.That(back).IsEqualTo(Named);
            await Assert.That(await ScalarAsync(address, Shape)).IsEqualTo(shape);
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
