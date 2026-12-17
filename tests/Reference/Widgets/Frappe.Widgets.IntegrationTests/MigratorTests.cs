using Frappe.Platform.Persistence.Migrations;
using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(nameof(MigratorTests))]
public sealed class MigratorTests(WidgetsApp app)
{
    private const string OwnRows = "(" + RowLevelSecurity.Predicate + ")";

    [Test]
    public async Task Migrator_RunAgain_ChangesNothingAndSucceeds()
    {
        // xmin names the transaction that last wrote a row: reference data that is already right is not written again.
        const string written = "SELECT string_agg(id || ':' || xmin::text, ',' ORDER BY id) FROM widgets.materials";
        await app.MigrateAsync(FrappeApp.RuntimeRole);
        var before = await app.ScalarAsOwnerAsync<string>(written);

        await app.MigrateAsync(FrappeApp.RuntimeRole);

        await Assert.That(await app.ScalarAsOwnerAsync<string>(written)).IsEqualTo(before);

        var policies = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM pg_policies WHERE schemaname = 'widgets' AND policyname = '{RowLevelSecurity.Policy}'"
        );
        // One policy per tenant table (widgets, parts, ledger, calibrations, the saga), however often the Migrator runs.
        await Assert.That(policies).IsEqualTo(5);
    }

    [Test]
    public async Task EveryTenantTable_HasRowLevelSecurityEnabledAndForced()
    {
        var unforced = await app.ScalarAsOwnerAsync<long>(
            """
            SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'widgets' AND c.relkind = 'r' 
              AND c.relname NOT IN ('__ef_migrations_history', 'outbox_messages', 'inbox_messages', 'inbox_watermarks', 'webhook_inbox')
              AND EXISTS (SELECT 1 FROM pg_attribute a WHERE a.attrelid = c.oid AND a.attname = 'tenant_id')
              AND NOT (c.relrowsecurity AND c.relforcerowsecurity)
            """
        );

        await Assert.That(unforced).IsEqualTo(0);
    }

    [Test]
    public async Task TableWithoutATenantPolicy_FailsThePolicyCoverageCheck()
    {
        await app.ExecuteAsOwnerAsync(
            "CREATE TABLE widgets.unprotected (id uuid PRIMARY KEY, tenant_id uuid NOT NULL)"
        );
        try
        {
            var act = async () => await app.MigrateAsync(FrappeApp.RuntimeRole);

            var exception = await Assert.That(act).Throws<PolicyCoverageException>();
            await Assert.That(exception!.Message).Contains("unprotected");
        }
        finally
        {
            await app.ExecuteAsOwnerAsync("DROP TABLE widgets.unprotected");
        }
    }

    [Test]
    public async Task MigrationThatCannotGetItsLock_GivesUpInsteadOfBlockingTheTable()
    {
        await using var traffic = new NpgsqlConnection(app.OwnerConnectionString);
        await traffic.OpenAsync();
        await using var transaction = await traffic.BeginTransactionAsync();
        await using var hold = new NpgsqlCommand("LOCK TABLE widgets.__ef_migrations_history", traffic, transaction);
        await hold.ExecuteNonQueryAsync();

        var act = async () =>
            await app.MigrateAsync(FrappeApp.RuntimeRole, services =>
                    services.Configure<MigratorOptions>(options => options.LockTimeout = TimeSpan.FromMilliseconds(200))
                )
                .WaitAsync(TimeSpan.FromSeconds(20));

        var exception = await Assert.That(act).Throws<PostgresException>();
        await Assert.That(exception!.SqlState).IsEqualTo(PostgresErrorCodes.LockNotAvailable);
    }

    [Test]
    public async Task RuntimeRoleThatBypassesRowLevelSecurity_IsRefused()
    {
        await app.ExecuteAsOwnerAsync("CREATE ROLE frappe_unrestricted NOLOGIN BYPASSRLS");
        try
        {
            var act = async () => await app.MigrateAsync("frappe_unrestricted");

            var exception = await Assert.That(act).Throws<PolicyCoverageException>();
            await Assert.That(exception!.Message).Contains("BYPASSRLS");
        }
        finally
        {
            await app.ExecuteAsOwnerAsync("DROP ROLE frappe_unrestricted");
        }
    }

    [Test]
    public async Task MigrationsHistory_LivesInsideTheModuleSchema()
    {
        var applied = await app.ScalarAsOwnerAsync<long>("SELECT count(*) FROM widgets.__ef_migrations_history");

        await Assert.That(applied).IsGreaterThanOrEqualTo(1);
    }

    [Test]
    [Arguments("tenant_isolation", "USING (true)")]
    [Arguments("tenant_isolation", "USING " + OwnRows + " WITH CHECK (true)")]
    [Arguments("tenant_isolation", "FOR SELECT USING " + OwnRows)]
    [Arguments("tenant_isolation", "TO postgres USING " + OwnRows)]
    [Arguments("one_more", "USING (true)")]
    public async Task PolicyThatLetsAnotherTenantIn_FailsThePolicyCoverageCheck(string policy, string rule)
    {
        await app.ExecuteAsOwnerAsync(
            $"""
            CREATE TABLE platform.drifted (id uuid PRIMARY KEY, tenant_id uuid NOT NULL);
            ALTER TABLE platform.drifted ENABLE ROW LEVEL SECURITY;
            ALTER TABLE platform.drifted FORCE ROW LEVEL SECURITY;
            CREATE POLICY tenant_isolation ON platform.drifted
              USING ({RowLevelSecurity.Predicate}) WITH CHECK ({RowLevelSecurity.Predicate});
            DROP POLICY IF EXISTS {policy} ON platform.drifted;
            CREATE POLICY {policy} ON platform.drifted {rule};
            """
        );
        try
        {
            var act = async () => await app.MigrateAsync(FrappeApp.RuntimeRole);

            var exception = await Assert.That(act).Throws<PolicyCoverageException>();
            await Assert.That(exception!.Message).Contains("drifted");
        }
        finally
        {
            await app.ExecuteAsOwnerAsync("DROP TABLE platform.drifted");
        }
    }

    [Test]
    public async Task PolicyThatOnlyNarrowsTheTenants_IsAccepted()
    {
        await app.ExecuteAsOwnerAsync(
            $"""
            CREATE TABLE platform.narrowed (id uuid PRIMARY KEY, tenant_id uuid NOT NULL);
            ALTER TABLE platform.narrowed ENABLE ROW LEVEL SECURITY;
            ALTER TABLE platform.narrowed FORCE ROW LEVEL SECURITY;
            CREATE POLICY tenant_isolation ON platform.narrowed
              USING ({RowLevelSecurity.Predicate}) WITH CHECK ({RowLevelSecurity.Predicate});
            CREATE POLICY never_deleted ON platform.narrowed AS RESTRICTIVE FOR DELETE USING (false)
            """
        );
        try
        {
            await app.MigrateAsync(FrappeApp.RuntimeRole);
        }
        finally
        {
            await app.ExecuteAsOwnerAsync("DROP TABLE platform.narrowed");
        }
    }
}
