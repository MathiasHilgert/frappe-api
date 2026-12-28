using Frappe.Hosting.Defaults.Internal.Tenancy;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Hosts.IntegrationTests;

public sealed class InMemoryTenantDirectoryTests
{
    [Test]
    [Arguments(true, "0134")]
    [Arguments(false, "01234")]
    public async Task List_PagesThroughItsTenants_InIdOrder_WithoutRepeatingOrSkipping(
        bool isActiveOnly,
        string expected
    )
    {
        Guid[] ids = [.. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).Order()];
        var directory = new InMemoryTenantDirectory(ids.Reverse());
        directory.Register(new TenantId(ids[2]), active: false);

        List<Guid> listed = [];
        TenantId? after = null;
        while (await PageAsync() is { Count: > 0 } page)
        {
            listed.AddRange(page.Select(tenant => tenant.Value));
            after = page[^1];
        }

        await Assert.That(string.Concat(listed.Select(id => Array.IndexOf(ids, id)))).IsEqualTo(expected);

        Task<IReadOnlyList<TenantId>> PageAsync() =>
            isActiveOnly
                ? directory.ListActiveAsync(after, 2, CancellationToken.None)
                : directory.ListKeptAsync(after, 2, CancellationToken.None);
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
