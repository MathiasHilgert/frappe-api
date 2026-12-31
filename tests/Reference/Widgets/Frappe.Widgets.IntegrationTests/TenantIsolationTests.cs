using Frappe.Widgets.Application.Calibrations.RequestCalibration;
using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class TenantIsolationTests(WidgetsApp app)
{
    private const string CountWidgets = "SELECT count(*) FROM widgets.widgets";
    private const string CountParts = "SELECT count(*) FROM widgets.widget_parts";

    [Test]
    public async Task Widget_OfOneTenant_IsInvisibleToAnother()
    {
        var owner = app.WidgetsClientFor(await app.NewTenantAsync());
        var other = app.WidgetsClientFor(await app.NewTenantAsync());
        var id = await owner.AssembleAsync();

        var seenByOwner = await owner.GetAsync(id);
        var seenByOther = await other.GetAsync(id);

        await Assert.That(seenByOwner.Value!.Value.Name).IsEqualTo("Sprocket");
        await Assert.That(seenByOther.Value!.Error.Code).IsEqualTo(WidgetErrors.NotFoundCode);
    }

    [Test]
    public async Task IgnoreQueryFilters_AsAnotherTenant_StillReturnsNoRows()
    {
        var owner = app.WidgetsClientFor(await app.NewTenantAsync());
        var other = app.WidgetsClientFor(await app.NewTenantAsync());
        await owner.AssembleAsync();
        var ownRows = -1;
        var foreignRows = -1;

        await owner.ReadAsync(
            async (services, token) =>
            {
                ownRows = await services
                    .GetRequiredService<WidgetsDbContext>()
                    .Widgets.IgnoreQueryFilters()
                    .CountAsync(token);
                return Result.Success;
            }
        );
        await other.ReadAsync(
            async (services, token) =>
            {
                foreignRows = await services
                    .GetRequiredService<WidgetsDbContext>()
                    .Widgets.IgnoreQueryFilters()
                    .CountAsync(token);
                return Result.Success;
            }
        );

        await Assert.That(ownRows).IsEqualTo(1);
        await Assert.That(foreignRows).IsEqualTo(0);
    }

    /// <summary>
    /// Row-level security lets the row in, since it is of whoever writes it: only the key knows whose the widget is.
    /// </summary>
    [Test]
    public async Task PartOfOneTenant_NeverHangsFromTheWidgetOfAnother()
    {
        var tenant = await app.NewTenantAsync();
        var other = await app.NewTenantAsync();
        var widget = await app.WidgetsClientFor(tenant).AssembleAsync();
        var insert = $"""
            INSERT INTO widgets.widget_parts (id, tenant_id, widget_id, name, quantity)
            VALUES (gen_random_uuid(), current_setting('app.tenant_id')::uuid, '{widget.Value}', 'Bolt', 1)
            RETURNING 1
            """;

        await Assert.That(await app.ScalarAsRuntimeAsync<int>(tenant, insert)).IsEqualTo(1);

        var refused = await Assert.That(() => app.ScalarAsRuntimeAsync<int>(other, insert)).Throws<PostgresException>();
        await Assert.That(refused!.ConstraintName).IsEqualTo("fk_widget_parts_widgets_tenant_id_widget_id");
    }

    [Test]
    public async Task RawSql_AsAnotherTenant_ReturnsNoRowsFromRootOrChildTables()
    {
        var tenant = await app.NewTenantAsync();
        var other = await app.NewTenantAsync();
        await app.WidgetsClientFor(tenant).AssembleAsync(parts: 3);

        await Assert.That(await app.ScalarAsRuntimeAsync<long>(tenant, CountWidgets)).IsEqualTo(1);
        await Assert.That(await app.ScalarAsRuntimeAsync<long>(tenant, CountParts)).IsEqualTo(3);
        await Assert.That(await app.ScalarAsRuntimeAsync<long>(other, CountWidgets)).IsEqualTo(0);
        await Assert.That(await app.ScalarAsRuntimeAsync<long>(other, CountParts)).IsEqualTo(0);
    }

    [Test]
    public async Task RawSql_WithNoTenant_IsDeniedEvenOnAConnectionThatHadOne()
    {
        var tenant = await app.NewTenantAsync();
        await app.WidgetsClientFor(tenant).AssembleAsync();
        var pooled = new NpgsqlConnectionStringBuilder(app.RuntimeConnectionString)
        {
            MaxPoolSize = 1,
            Pooling = true,
            NoResetOnClose = true,
            MaxAutoPrepare = 0,
        };
        await using var dataSource = NpgsqlDataSource.Create(pooled.ConnectionString);

        long withTenant;
        await using (var connection = await dataSource.OpenConnectionAsync())
        {
            await using var transaction = await connection.BeginTransactionAsync();
            await using var setTenant = new NpgsqlCommand(
                "SELECT set_config('app.tenant_id', $1, true)",
                connection,
                transaction
            );
            setTenant.Parameters.Add(new NpgsqlParameter { Value = tenant.Value.ToString("D") });
            await setTenant.ExecuteNonQueryAsync();
            await using var count = new NpgsqlCommand(CountWidgets, connection, transaction);
            withTenant = (long)(await count.ExecuteScalarAsync())!;
            await transaction.CommitAsync();
        }

        // The pool holds one connection, so this is the same server session, now without a tenant.
        long withoutTenant;
        string? leftover;
        await using (var connection = await dataSource.OpenConnectionAsync())
        {
            await using var count = new NpgsqlCommand(CountWidgets, connection);
            withoutTenant = (long)(await count.ExecuteScalarAsync())!;
            await using var setting = new NpgsqlCommand("SELECT current_setting('app.tenant_id', true)", connection);
            leftover = await setting.ExecuteScalarAsync() as string;
        }

        await Assert.That(withTenant).IsEqualTo(1);
        await Assert.That(withoutTenant).IsEqualTo(0);
        // Not NULL: the setting now exists in the session, empty. The policy must treat it as no tenant.
        await Assert.That(leftover).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task TwoTenants_InterleavedOnOneServerConnection_NeverSeeEachOther()
    {
        var first = await app.NewTenantAsync();
        var second = await app.NewTenantAsync();
        await app.WidgetsClientFor(first).AssembleAsync("Only one");
        await app.WidgetsClientFor(second).AssembleAsync("One of two");
        await app.WidgetsClientFor(second).AssembleAsync("Two of two");
        var pooled = new NpgsqlConnectionStringBuilder(app.RuntimeConnectionString)
        {
            MaxPoolSize = 1,
            Pooling = true,
            NoResetOnClose = true,
            MaxAutoPrepare = 0,
        };
        await using var dataSource = NpgsqlDataSource.Create(pooled.ConnectionString);
        List<long> seen = [];

        // What a transaction-mode pooler does: consecutive transactions of different tenants on one session.
        foreach (var tenant in (TenantId[])[first, second, first, second])
        {
            await using var connection = await dataSource.OpenConnectionAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await using var setTenant = new NpgsqlCommand(
                "SELECT set_config('app.tenant_id', $1, true)",
                connection,
                transaction
            );
            setTenant.Parameters.Add(new NpgsqlParameter { Value = tenant.Value.ToString("D") });
            await setTenant.ExecuteNonQueryAsync();
            await using var count = new NpgsqlCommand(CountWidgets, connection, transaction);
            seen.Add((long)(await count.ExecuteScalarAsync())!);
            await transaction.CommitAsync();
        }

        await Assert.That(seen).IsEquivalentTo([1L, 2L, 1L, 2L], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task RawInsert_OfAnotherTenantsRow_IsRejectedByThePolicy()
    {
        var tenant = await app.NewTenantAsync();
        var other = await app.NewTenantAsync();
        var insert =
            "INSERT INTO widgets.widgets (id, name, status, created_at, created_by, modified_at, modified_by, tenant_id, version) "
            + $"VALUES (gen_random_uuid(), 'Smuggled', 'active', now(), 'x', now(), 'x', '{other.Value:D}', 1)";

        var act = async () => await app.ScalarAsRuntimeAsync<object>(tenant, insert);

        var exception = await Assert.That(act).Throws<PostgresException>();
        await Assert.That(exception!.SqlState).IsEqualTo(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Test]
    public async Task RuntimeRole_IsNeitherSuperuserNorOwnerAndCannotBypassRowLevelSecurity()
    {
        var unrestricted = await app.ScalarAsOwnerAsync<bool>(
            $"SELECT rolsuper OR rolbypassrls FROM pg_roles WHERE rolname = '{FrappeApp.RuntimeRole}'"
        );
        var ownedTables = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM pg_tables WHERE schemaname = 'widgets' AND tableowner = '{FrappeApp.RuntimeRole}'"
        );
        var connectedAs = await app.ScalarAsRuntimeAsync<string>(tenant: null, "SELECT current_user::text");

        await Assert.That(unrestricted).IsFalse();
        await Assert.That(ownedTables).IsEqualTo(0);
        await Assert.That(connectedAs).IsEqualTo(FrappeApp.RuntimeRole);
    }

    [Test]
    public async Task EveryTableWithRowsOfATenant_IsEmptyForAnotherTenantAndForNone()
    {
        var tenant = await app.NewTenantAsync();
        var other = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var widget = await client.AssembleAsync();
        await client.SendAsync<RequestCalibration, Result<CalibrationId>>(new(widget));
        var tables = await app.ScalarAsOwnerAsync<string>(
            "SELECT string_agg(tablename, ',' ORDER BY tablename) FROM pg_policies WHERE schemaname = 'widgets'"
        );
        List<string> used = [];
        await FrappeApp.WaitUntilAsync(
            async () =>
            {
                used.Clear();
                foreach (var table in tables!.Split(','))
                {
                    if (await app.ScalarAsRuntimeAsync<long>(tenant, $"SELECT count(*) FROM widgets.{table}") > 0)
                        used.Add(table);
                }

                return used.Count == tables.Split(',').Length;
            },
            "the tenant has rows in every table"
        );

        foreach (var table in used)
        {
            await Assert.That(await CountAsync(other, table)).IsEqualTo(0).Because(table);
            await Assert.That(await CountAsync(tenant: null, table)).IsEqualTo(0).Because(table);
        }

        Task<long> CountAsync(TenantId? tenant, string table) =>
            app.ScalarAsRuntimeAsync<long>(tenant, $"SELECT count(*) FROM widgets.{table}");
    }

    [Test]
    public async Task SameName_InTwoTenants_DoesNotCollide()
    {
        var first = app.WidgetsClientFor(await app.NewTenantAsync());
        var second = app.WidgetsClientFor(await app.NewTenantAsync());

        var one = await first.AssembleAsync("Shared name");
        var two = await second.AssembleAsync("Shared name");

        await Assert.That(one).IsNotEqualTo(two);
    }
}
