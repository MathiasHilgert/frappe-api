using Frappe.Businesses.Application.Businesses;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Persistence;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Frappe.Businesses.IntegrationTests.Tenancy;

/// <summary>
/// A message that says no language asks for the one of its business with its unit of work open. As many of them at once as
/// connections there are would wait for each other, if each one needed a second connection to ask.
/// </summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class LanguageUnderLoadTests(BusinessesApp app)
{
    [Test]
    public async Task EveryConnectionIsTaken_AndEachWorkStillLearnsItsLanguage()
    {
        var most = app.Services.GetRequiredService<IOptions<PersistenceOptions>>().Value.MaxConnections;
        List<TenantId> businesses = [];
        for (var number = 0; number < most; number++)
            businesses.Add(new(await app.NewBusinessAsync(app.People.Register("Juana").Id, language: "es")));

        await using (var forget = app.Services.CreateAsyncScope())
            foreach (var business in businesses)
                await forget
                    .ServiceProvider.GetRequiredService<ICache>()
                    .InvalidateAsync(CacheKeys.InTenant(business, BusinessLanguage.Name), CancellationToken.None);

        TaskCompletionSource everyoneIsIn = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiting = most;
        var languages = await Task.WhenAll(businesses.Select(AskAsync)).WaitAsync(TimeSpan.FromSeconds(10));

        await Assert.That(languages).ContainsOnly(language => language is "es");

        async Task<string?> AskAsync(TenantId business)
        {
            await using var scope = app.Services.CreateAsyncScope();
            await using var work = await scope
                .ServiceProvider.GetRequiredService<IUnitOfWorkFactory>()
                .BeginAsync(scope.ServiceProvider, new(business, ReadOnly: true), CancellationToken.None);
            if (Interlocked.Decrement(ref waiting) == 0)
                everyoneIsIn.SetResult();

            await everyoneIsIn.Task;
            var locales = scope.ServiceProvider.GetRequiredService<ITenantLocales>();
            return (await locales.DefaultOfAsync(business, CancellationToken.None))?.Value;
        }
    }
}
