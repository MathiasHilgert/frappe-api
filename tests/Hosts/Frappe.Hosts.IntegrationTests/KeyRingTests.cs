using Frappe.Api;
using Frappe.Jobs;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosts.IntegrationTests;

[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
public sealed class KeyRingTests(HostsApp app)
{
    [Test]
    public async Task ValueOneHostProtects_IsReadableInAnother_BecauseTheRingIsInPostgreSql()
    {
        await using var api = new HostFactory<ApiHost>(app);
        await using var jobs = new HostFactory<JobsHost>(app);

        var token = Protector(api.Services).Protect("hello");

        await Assert.That(Protector(jobs.Services).Unprotect(token)).IsEqualTo("hello");
        await Assert
            .That(await app.ScalarAsOwnerAsync<long>("SELECT count(*) FROM platform.data_protection_keys"))
            .IsGreaterThanOrEqualTo(1);
    }

    private static IDataProtector Protector(IServiceProvider services) =>
        services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test");
}
