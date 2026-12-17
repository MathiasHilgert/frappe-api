using Frappe.Hosting.Defaults.Internal.Tenancy;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Hosts.IntegrationTests;

public sealed class InMemoryTenantDirectoryTests
{
    [Test]
    public async Task ListActive_PagesThroughActiveTenants_InIdOrder_WithoutRepeatingOrSkipping()
    {
        Guid[] ids = [.. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).Order()];
        var directory = new InMemoryTenantDirectory(ids.Reverse());
        directory.Register(new TenantId(ids[2]), active: false);

        List<Guid> listed = [];
        TenantId? after = null;
        while (await directory.ListActiveAsync(after, 2, CancellationToken.None) is { Count: > 0 } page)
        {
            listed.AddRange(page.Select(tenant => tenant.Value));
            after = page[^1];
        }

        await Assert.That(listed.SequenceEqual([ids[0], ids[1], ids[3], ids[4]])).IsTrue();
    }

    [Test]
    public async Task InactiveTenant_Exists_AndIsNotActive()
    {
        var directory = new InMemoryTenantDirectory();
        var tenant = new TenantId(Guid.CreateVersion7());
        directory.Register(tenant, active: false);

        await Assert.That(await directory.ExistsAsync(tenant, CancellationToken.None)).IsTrue();
        await Assert.That(await directory.IsActiveAsync(tenant, CancellationToken.None)).IsFalse();
        await Assert
            .That(await directory.ExistsAsync(new TenantId(Guid.CreateVersion7()), CancellationToken.None))
            .IsFalse();
    }
}
