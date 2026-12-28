using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Scheduling;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A tenant that is erased leaves every table that carries it, whoever wrote the module.</summary>
[ClassDataSource<RetentionApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(JobsApp.Key)]
public sealed class TenantErasureTests(RetentionApp app)
{
    private const string Job = "platform.empty_erased_tenants";

    /// <summary>The files of the pictures are in no table, and Media deletes them.</summary>
    private const string FilesJob = "media.erase_files";

    [Test]
    public async Task ErasedTenant_LeavesEveryTableThatCarriesIt_AndNobodyElseDoes()
    {
        var (gone, stays) = (await NewTenantWithDataAsync(), await NewTenantWithDataAsync());
        var before = await TablesWithAsync(gone);
        await EraseAsync(gone);
        var missing = (await FindAsync(gone))!.Missing;

        await RunAsync(JobOutcome.Completed);

        await Assert.That(missing).Contains("platform").And.Contains("widgets");
        await Assert
            .That(before)
            .Contains("widgets.widgets")
            .And.Contains("widgets.outbox_messages")
            .And.Contains("platform.idempotency_keys")
            .And.Contains("platform.feature_flags");
        await Assert.That(await TablesWithAsync(gone)).IsEmpty();
        await Assert.That(await TablesWithAsync(stays)).IsEquivalentTo(before);
        await Assert.That((await FindAsync(gone))!.Missing).DoesNotContain("widgets").And.DoesNotContain("platform");
        await Assert.That(await FindAsync(stays)).IsNull();
    }

    /// <summary>A message that was on its way writes in a tenant that is not there any more.</summary>
    [Test]
    public async Task WhatArrivesLate_LeavesThreeDaysAfter()
    {
        var tenant = await NewTenantWithDataAsync();
        await EraseAsync(tenant);
        await RunAsync(JobOutcome.Completed);
        await RunAsync(JobOutcome.Completed, FilesJob);
        await AddDataAsync(tenant);

        await RunAsync(JobOutcome.Completed);
        var late = await TablesWithAsync(tenant);
        await AskedDaysAgoAsync(tenant, 3);
        await RunAsync(JobOutcome.Completed);
        await RunAsync(JobOutcome.Completed, FilesJob);

        await Assert.That(late).IsNotEmpty();
        await Assert.That(await TablesWithAsync(tenant)).IsEmpty();
        await Assert.That((await FindAsync(tenant))!.IsOver).IsTrue();
    }

    /// <summary>A row that somebody wrote in the database has nobody emptied: only who has the key of the seals asks.</summary>
    [Test]
    public async Task ErasureThatNobodySigned_EmptiesNothing()
    {
        var tenant = await NewTenantWithDataAsync();
        var before = await TablesWithAsync(tenant);
        await EraseAsync(tenant);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.tenant_erasures SET asked_at = asked_at - interval '1 day' WHERE tenant_id = '{tenant}'"
        );

        await RunAsync(JobOutcome.Completed);

        await Assert.That(await TablesWithAsync(tenant)).IsEquivalentTo(before);
    }

    [Test]
    public async Task ModuleThatCannotBeEmptied_IsStillMissing_AndStopsNoOther()
    {
        var (stuck, free) = (await NewTenantWithDataAsync(), await NewTenantWithDataAsync());
        await app.ExecuteAsOwnerAsync(
            $"""
            CREATE FUNCTION public.hold() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'held'; END; $$;
            CREATE TRIGGER holds BEFORE DELETE ON widgets.widgets FOR EACH ROW WHEN (OLD.tenant_id = '{stuck}') EXECUTE FUNCTION public.hold();
            """
        );
        await EraseAsync(stuck);
        await EraseAsync(free);

        await RunAsync(JobOutcome.Failed);
        var missing = (await FindAsync(stuck))!.Missing;
        var others = await TablesWithAsync(free);
        await app.ExecuteAsOwnerAsync("DROP TRIGGER holds ON widgets.widgets; DROP FUNCTION public.hold()");
        await RunAsync(JobOutcome.Completed);

        await Assert.That(missing).Contains("widgets").And.DoesNotContain("platform");
        await Assert.That(others).IsEmpty();
        await Assert.That(await TablesWithAsync(stuck)).IsEmpty();
    }

    /// <summary>It is asked for with whatever says that the tenant is erased: neither is there without the other.</summary>
    [Test]
    public async Task ErasureOutsideOfAUnitOfWork_IsRefused()
    {
        var tenant = await app.NewTenantAsync();
        await using var scope = app.Services.CreateAsyncScope();
        var erasures = scope.ServiceProvider.GetRequiredService<ITenantErasures>();

        await Assert
            .That(async () => await erasures.AskAsync(tenant, CancellationToken.None))
            .Throws<InvalidOperationException>();
    }

    private async Task RunAsync(JobOutcome expected, string job = Job) =>
        await Assert
            .That(await app.Launcher.RunAsync(job, TimeProvider.System.GetUtcNow(), CancellationToken.None))
            .IsEqualTo(expected);

    private async Task EraseAsync(TenantId tenant)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await using var session = await scope
            .ServiceProvider.GetRequiredService<IUnitOfWorkFactory>()
            .BeginAsync(scope.ServiceProvider, new(Tenant: null, ReadOnly: false), CancellationToken.None);
        var erasures = scope.ServiceProvider.GetRequiredService<ITenantErasures>();
        await erasures.AskAsync(tenant, CancellationToken.None);
        await erasures.AskAsync(tenant, CancellationToken.None);
        await Assert.That(await session.CommitAsync(CancellationToken.None)).IsNull();
    }

    private async Task AskedDaysAgoAsync(TenantId tenant, int days)
    {
        var at = TimeProvider.System.GetUtcNow().AddDays(-days);
        var signature = app
            .Services.GetRequiredService<IAuditSeals>()
            .SignErasure(tenant.Value, ActorReference.OfTenant(tenant), at);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.tenant_erasures SET asked_at = '{at:O}', signature = '{signature}' WHERE tenant_id = '{tenant}'"
        );
    }

    private async Task<TenantErasure?> FindAsync(TenantId tenant)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<ITenantErasures>()
            .FindAsync(tenant, CancellationToken.None);
    }

    private async Task<TenantId> NewTenantWithDataAsync()
    {
        var tenant = await app.NewTenantAsync();
        await AddDataAsync(tenant);
        return tenant;
    }

    private async Task AddDataAsync(TenantId tenant)
    {
        await app.WidgetsClientFor(tenant).AssembleAsync($"{Guid.NewGuid():N}");
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO platform.idempotency_keys
              (tenant_id, principal, key, request_hash, holder, status, lease_expires_at, created_at, expires_at)
            VALUES ('{tenant}', 'u', gen_random_uuid()::text, 'h', gen_random_uuid(), 'completed', now(), now(), now());
            INSERT INTO platform.feature_flags (tenant_id, name, enabled) VALUES ('{tenant}', gen_random_uuid()::text, true);
            INSERT INTO widgets.outbox_messages (id, tenant_id, subject, source, payload, occurred_at, correlation_id, error)
            VALUES (gen_random_uuid(), '{tenant}', 's', 'test', 'x', now(), 'c', 'refused');
            INSERT INTO widgets.outbox_messages (id, tenant_id, subject, source, payload, occurred_at, correlation_id, published_at)
            VALUES (gen_random_uuid(), '{tenant}', 's', 'test', 'x', now(), 'c', now() - interval '2 days');
            """
        );
    }

    /// <summary>
    /// The tables that say something of the tenant, found in the database and not in the model. The messages that wait
    /// to be published, or were today, go the second time, and the audit has a role of its own.
    /// </summary>
    private async Task<IReadOnlyList<string>> TablesWithAsync(TenantId tenant)
    {
        var tables = await app.ScalarAsOwnerAsync<string[]>(
            """
            SELECT array_agg(table_schema || '.' || table_name ORDER BY table_schema, table_name) FROM information_schema.columns
            WHERE column_name = 'tenant_id' AND table_schema IN ('widgets', 'platform')
              AND table_name NOT LIKE 'audit\_%' AND table_name NOT IN ('tenant_erasures', 'global_changes', 'inbox_messages', 'inbox_watermarks', 'webhook_inbox')
            """
        );
        List<string> found = [];
        foreach (var table in tables!)
        {
            var isOver = table.EndsWith("outbox_messages", StringComparison.Ordinal)
                ? " AND (error IS NOT NULL OR published_at < now() - interval '1 day')"
                : string.Empty;
            if (
                await app.ScalarAsOwnerAsync<long>($"SELECT count(*) FROM {table} WHERE tenant_id = '{tenant}'{isOver}")
                > 0
            )
                found.Add(table);
        }

        return found;
    }
}
