using Frappe.Audit.IntegrationTests.Entries;
using Frappe.Audit.IntegrationTests.Seals;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Scheduling;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Audit.IntegrationTests.Operators;

/// <summary>When a tenant is erased the audit empties itself of it, and says that it did.</summary>
[ClassDataSource<AuditJobsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(AuditJobsApp.Key)]
public sealed class EraseTenantsTests(AuditJobsApp app)
{
    [Test]
    public async Task TenantsThatWereErased_LeaveTheAudit_WithAnErasureEach()
    {
        TenantId[] tenants = [await app.NewTenantAsync(), await app.NewTenantAsync()];
        foreach (var tenant in tenants)
        {
            using var ana = Reader.Of(app, tenant, Reader.Everything);
            await ana.AssembleAsync("Red");
            await AskAsync(tenant);
        }

        await Assert.That(await app.RunJobAsync("audit.erase_tenants")).IsEqualTo(JobOutcome.Completed);

        foreach (var tenant in tenants)
        {
            var left = await app.ScalarAsAuditorAsync<long>(
                $"SELECT count(*) FROM platform.audit_targets WHERE tenant_id = '{tenant}' AND fields IS NOT NULL"
            );
            var erasures = await app.ScalarAsOwnerAsync<long>(
                $"SELECT count(*) FROM audit.erasures WHERE actor_kind = 'tenant' AND actor_key = '{tenant}' AND erased_at IS NOT NULL"
            );
            await Assert.That((left, erasures)).IsEqualTo((0L, 1L));
            await using var scope = app.Services.CreateAsyncScope();
            var erasure = await scope
                .ServiceProvider.GetRequiredService<ITenantErasures>()
                .FindAsync(tenant, CancellationToken.None);
            await Assert.That(erasure!.Missing).DoesNotContain("audit_log").And.Contains("audit");
        }
    }

    private async Task AskAsync(TenantId tenant)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await using var session = await scope
            .ServiceProvider.GetRequiredService<IUnitOfWorkFactory>()
            .BeginAsync(scope.ServiceProvider, new(Tenant: null, ReadOnly: false), CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<ITenantErasures>().AskAsync(tenant, CancellationToken.None);
        await Assert.That(await session.CommitAsync(CancellationToken.None)).IsNull();
    }
}
