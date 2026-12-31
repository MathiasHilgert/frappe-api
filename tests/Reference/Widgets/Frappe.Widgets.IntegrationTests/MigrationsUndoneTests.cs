using Frappe.Platform.Persistence;
using Frappe.Platform.Persistence.Migrations;
using Frappe.Translations.Infrastructure;
using Frappe.Widgets.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>In a database of its own: the one of the session is used by every other test.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class MigrationsUndoneTests(WidgetsApp app)
{
    [Test]
    [Arguments(typeof(WidgetsModule), "widgets", "PhotoFromMedia")]
    [Arguments(typeof(TranslationsModule), "translations", "OutboxClaims")]
    public async Task KeyThatCarriesTheTenant_IsUndone_AndDoneAgain(Type module, string schema, string before)
    {
        var database = $"undone_{schema}";
        await app.ExecuteAsOwnerAsync($"CREATE DATABASE {database}");
        try
        {
            var address = new NpgsqlConnectionStringBuilder(app.OwnerConnectionString)
            {
                Database = database,
                Pooling = false,
            }.ConnectionString;
            var type = module.Assembly.GetTypes().Single(one => one.IsSubclassOf(typeof(ModuleDbContext)));
            await using var context = ModuleDbContextFactory.Create(type, schema, address);
            var migrator = context.GetService<IMigrator>();
            var target = context
                .Database.GetMigrations()
                .Single(name => name.EndsWith(before, StringComparison.Ordinal));

            await migrator.MigrateAsync();
            await migrator.MigrateAsync(target);
            await Assert.That((await context.Database.GetAppliedMigrationsAsync()).Last()).IsEqualTo(target);

            await migrator.MigrateAsync();
            await Assert.That(await context.Database.GetPendingMigrationsAsync()).IsEmpty();
        }
        finally
        {
            await app.ExecuteAsOwnerAsync($"DROP DATABASE {database} WITH (FORCE)");
        }
    }
}
