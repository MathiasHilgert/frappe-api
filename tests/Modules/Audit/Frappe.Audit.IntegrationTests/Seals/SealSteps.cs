using Frappe.Audit.IntegrationTests.Entries;
using Frappe.Audit.IntegrationTests.Operators;
using Frappe.Platform.Application.Abstractions.Blobs;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Scheduling;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Audit.IntegrationTests.Seals;

/// <summary>What the tests of the seals do to the audit, and ask of it.</summary>
internal static class SealSteps
{
    private static readonly string[] Tables = ["entries", "targets", "origins"];

    public static BlobName NameOf(long run) => BlobName.Of("audit", "seals", $"{run:D10}.json");

    public static async Task SealAsync(this AuditJobsApp app) =>
        await Assert.That(await app.RunJobAsync("audit.seal_audit")).IsEqualTo(JobOutcome.Completed);

    public static Task<JobOutcome> RunJobAsync(this AuditJobsApp app, string name) =>
        app.Launcher.RunAsync(name, TimeProvider.System.GetUtcNow(), CancellationToken.None);

    /// <summary>A tenant is erased, and the audit empties itself of it.</summary>
    public static async Task EraseTenantAsync(this AuditJobsApp app, TenantId tenant)
    {
        await app.AskToEraseAsync(tenant);
        await Assert.That(await app.RunJobAsync("audit.erase_tenants")).IsEqualTo(JobOutcome.Completed);
    }

    /// <summary>What the module that owns the tenants does when it erases one.</summary>
    public static async Task AskToEraseAsync(this AuditJobsApp app, TenantId tenant)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await using var session = await scope
            .ServiceProvider.GetRequiredService<IUnitOfWorkFactory>()
            .BeginAsync(scope.ServiceProvider, new(Tenant: null, ReadOnly: false), CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<ITenantErasures>().AskAsync(tenant, CancellationToken.None);
        await Assert.That(await session.CommitAsync(CancellationToken.None)).IsNull();
    }

    public static Task<long> LastAsync(this AuditJobsApp app) =>
        app.ScalarAsAuditorAsync<long>("SELECT coalesce(max(run), 0) FROM platform.audit_seals");

    /// <summary>What every seal there is says of the audit.</summary>
    public static async Task<IReadOnlyList<(long Seal, string Problem, string Detail)>> ProblemsAsync(
        this AuditJobsApp app
    )
    {
        var lines = await app.ShowAsync("verify-audit", "--from", "1");
        return
        [
            .. lines
                .Where(line => line.TryGetProperty("problem", out _))
                .Select(line =>
                    (
                        line.GetProperty("seal").GetInt64(),
                        line.GetProperty("problem").GetString()!,
                        line.GetProperty("detail").GetString()!
                    )
                ),
        ];
    }

    public static async Task<Guid> WriteAsync(this AuditJobsApp app, TenantId tenant, string? at = null)
    {
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        await ana.AssembleAsync($"{Guid.NewGuid():N}");
        var id = await app.ScalarAsAuditorAsync<Guid>(
            $"SELECT id FROM platform.audit_entries WHERE tenant_id = '{tenant}' ORDER BY occurred_at DESC, id DESC LIMIT 1"
        );
        if (at is not null)
        {
            await app.ExecuteAsOwnerAsync(
                $"""
                CREATE TEMP TABLE moved AS SELECT * FROM platform.audit_targets WHERE entry_id = '{id}';
                DELETE FROM platform.audit_targets WHERE entry_id = '{id}';
                UPDATE platform.audit_entries SET occurred_at = '{at}' WHERE id = '{id}';
                UPDATE platform.audit_origins SET occurred_at = '{at}' WHERE entry_id = '{id}';
                UPDATE moved SET occurred_at = '{at}';
                INSERT INTO platform.audit_targets SELECT * FROM moved;
                """
            );
        }

        return id;
    }

    public static Task KeepAsync(this AuditJobsApp app, TenantId tenant) =>
        app.ExecuteAsOwnerAsync(
            string.Join(
                ' ',
                Tables.Select(table =>
                    $"CREATE TABLE public.kept_{table} AS SELECT * FROM platform.audit_{table} WHERE tenant_id = '{tenant}';"
                )
            )
        );

    public static Task PutBackAsync(this AuditJobsApp app, TenantId tenant) =>
        app.ExecuteAsOwnerAsync(
            $"""
            DELETE FROM platform.audit_targets WHERE tenant_id = '{tenant}';
            DELETE FROM platform.audit_origins WHERE tenant_id = '{tenant}' OR entry_id IN (SELECT entry_id FROM public.kept_origins);
            DELETE FROM platform.audit_entries WHERE tenant_id = '{tenant}' OR (action LIKE 'widgets.%' AND tenant_id IS NULL);
            INSERT INTO platform.audit_entries SELECT * FROM public.kept_entries;
            INSERT INTO platform.audit_targets SELECT * FROM public.kept_targets;
            INSERT INTO platform.audit_origins SELECT * FROM public.kept_origins;
            DROP TABLE public.kept_entries, public.kept_targets, public.kept_origins;
            """
        );
}
