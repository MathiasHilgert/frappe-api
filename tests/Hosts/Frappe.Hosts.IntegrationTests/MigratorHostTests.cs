using Frappe.Hosting.Defaults;
using Frappe.Hosting.Modules;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>Nothing starts until the Migrator ends, so one that cannot start stops a whole deployment.</summary>
[ClassDataSource<EmptyDatabase>(Shared = SharedType.PerClass)]
public sealed class MigratorHostTests(EmptyDatabase app)
{
    [Test]
    public async Task Migrator_StartsWithEveryModule_AndMigrates()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(app.Settings);
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                [$"{MigratorOptions.Section}:ConnectionString"] = app.OwnerConnectionString,
                [$"{MigratorOptions.Section}:RuntimeRole"] = Platform.Testing.FrappeApp.RuntimeRole,
            }
        );
        builder.AddFrappeDefaults(HostRole.Migrator);
        builder.AddModules(FrappeModules.All);

        using var host = builder.Build();
        await host.StartAsync();
        await host.Services.GetRequiredService<ISchemaMigrator>().MigrateAsync(CancellationToken.None);
        await host.StopAsync();

        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'identity' AND table_name = 'registrations'"
                )
            )
            .IsEqualTo(1);
    }
}
