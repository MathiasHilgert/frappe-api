using Frappe.Branches.Infrastructure.Persistence;
using Frappe.Platform.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Frappe.Branches.IntegrationTests.Profiles;

/// <summary>In a database of its own: the one of the session is used by every other test.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerClass)]
public sealed class ProfileMigrationTests(BranchesApp app)
{
    private const string Database = "branches_before_their_profile";

    private const string Told =
        "es-AR|{\"original\": \"Un patio\"}|{wifi,patio}|https://b.com|esquina|esquina|esquina|esquina|7|ana";

    /// <summary>
    /// The version goes on, or what is asked to be translated next would be taken for old. What was encrypted is of the
    /// table it was in, and is not copied to where nobody could read it.
    /// </summary>
    [Test]
    public async Task WhatABranchToldOfItself_GoesToItsProfile_AndBack()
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
            var (before, after) = (Named("ClosingDecisions"), Named("BranchProfiles"));
            await migrator.MigrateAsync(before);
            await ExecuteAsync(
                address,
                """
                INSERT INTO branches.branch_types
                SELECT (jsonb_populate_record(NULL::branches.branch_types, (
                    SELECT jsonb_object_agg(column_name, CASE
                        WHEN column_name = 'id' THEN '"stand"'::jsonb WHEN data_type = 'jsonb' THEN '{"en": "Stand"}'
                        WHEN data_type = 'boolean' THEN 'false' WHEN data_type = 'ARRAY' THEN '[]' ELSE '1' END)
                    FROM information_schema.columns WHERE table_schema = 'branches' AND table_name = 'branch_types'))).*;
                INSERT INTO branches.branches (id, tenant_id, name, folded_name, type, offers, country, locality_code,
                    is_address_public, currency, language, description, tags, website, instagram, facebook, tiktok, x, phone,
                    created_at, created_by, modified_at, modified_by, version)
                SELECT gen_random_uuid(), gen_random_uuid(), 'Palermo', 'palermo', 'stand', '{pickup}', 'AR', 'AR-02000010',
                    true, 'ARS', 'es-AR', '{"original": "Un patio"}', '{wifi,patio}', 'https://b.com', 'esquina', 'esquina',
                    'esquina', 'esquina', 'key:secret', now(), 'ana', now(), 'ana', 7
                FROM generate_series(1, 2);
                """
            );

            await migrator.MigrateAsync(after);
            var moved = await ReadAsync(address, "branch_profiles");
            var ofItsBranch = await ScalarAsync(
                address,
                """
                SELECT count(*)::text FROM branches.branch_profiles JOIN branches.branches USING (id, tenant_id)
                WHERE phone IS NULL AND whatsapp IS NULL AND email IS NULL
                """
            );
            await migrator.MigrateAsync(before);
            var back = await ReadAsync(address, "branches");

            await Assert.That(moved).IsEqualTo($"{Told}\n{Told}");
            await Assert.That(ofItsBranch).IsEqualTo("2");
            await Assert.That(back).IsEqualTo(moved);

            string Named(string migration) =>
                context.Database.GetMigrations().Single(name => name.EndsWith(migration, StringComparison.Ordinal));
        }
        finally
        {
            await app.ExecuteAsOwnerAsync($"DROP DATABASE {Database} WITH (FORCE)");
        }
    }

    private static Task<string?> ReadAsync(string address, string table) =>
        ScalarAsync(
            address,
            $"""
            SELECT string_agg(concat_ws('|', language, description, tags, website, instagram, facebook, tiktok, x, version,
                created_by), E'\n') FROM branches.{table}
            """
        );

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
}
