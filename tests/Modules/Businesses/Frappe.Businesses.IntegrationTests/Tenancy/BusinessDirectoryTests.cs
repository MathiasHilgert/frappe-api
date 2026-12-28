using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Businesses.IntegrationTests.Tenancy;

/// <summary>What the platform asks of the tenants, answered with the businesses that exist.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class BusinessDirectoryTests(BusinessesApp app)
{
    [Test]
    [Arguments("open", true, true)]
    [Arguments("closing", false, true)]
    [Arguments("suspended", false, true)]
    [Arguments("archived", false, true)]
    [Arguments("erased", false, false)]
    public async Task Business_IsActiveWhileOpen_AndKeptUntilErased(string state, bool isActive, bool isKept)
    {
        var directory = app.Services.GetRequiredService<ITenantDirectory>();
        TenantId business = new(await app.NewBusinessAsync(Guid.CreateVersion7()));
        if (state is not "open")
            await app.BringToAsync(business.Value, state);

        await Assert.That(await directory.IsActiveAsync(business, CancellationToken.None)).IsEqualTo(isActive);
        await Assert.That(await directory.ExistsAsync(business, CancellationToken.None)).IsEqualTo(isKept);
        await Assert.That((await EveryAsync(directory.ListActiveAsync)).Contains(business)).IsEqualTo(isActive);
        await Assert.That((await EveryAsync(directory.ListKeptAsync)).Contains(business)).IsEqualTo(isKept);
    }

    [Test]
    public async Task TenantThatNeverWas_IsNeitherActiveNorKept()
    {
        var directory = app.Services.GetRequiredService<ITenantDirectory>();
        TenantId nobody = new(Guid.CreateVersion7());

        await Assert.That(await directory.IsActiveAsync(nobody, CancellationToken.None)).IsFalse();
        await Assert.That(await directory.ExistsAsync(nobody, CancellationToken.None)).IsFalse();
    }

    [Test]
    public async Task Business_IsSpokenTo_InTheLanguageItWritesIn()
    {
        using var client = app.Person(Guid.CreateVersion7());
        using var created = await client.CreateAsync(
            new
            {
                name = "Noche",
                mainType = "bar",
                language = "es",
            }
        );
        TenantId business = new((await created.JsonAsync()).GetProperty("id").GetGuid());
        await using var scope = app.Services.CreateAsyncScope();
        var locales = scope.ServiceProvider.GetRequiredService<ITenantLocales>();

        await Assert.That((await locales.DefaultOfAsync(business, CancellationToken.None))!.Value).IsEqualTo("es");
        await Assert.That(await locales.DefaultOfAsync(new(Guid.CreateVersion7()), CancellationToken.None)).IsNull();
    }

    private static async Task<IReadOnlyList<TenantId>> EveryAsync(
        Func<TenantId?, int, CancellationToken, Task<IReadOnlyList<TenantId>>> list
    )
    {
        List<TenantId> all = [];
        TenantId? last = null;
        while (await list(last, 7, CancellationToken.None) is { Count: > 0 } page)
        {
            all.AddRange(page);
            last = page[^1];
        }

        return all;
    }
}
