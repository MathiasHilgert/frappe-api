using Frappe.Hosting.Defaults;
using Frappe.Hosting.Modules;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence.Migrations;

// The Schema role: applies every module's migrations as the owner role, protects every table, loads the data the
// modules ship, then exits.
// Runtime hosts start only after this process succeeds, and never migrate.
if (await HostArguments.AnswerAsync(args, HostRole.Migrator, FrappeModules.All) is { } answered)
    return answered;

var builder = Host.CreateApplicationBuilder(args);
builder.AddFrappeDefaults(HostRole.Migrator);
builder.AddModules(FrappeModules.All);

using var host = builder.Build();
await host.StartAsync();
await host.Services.GetRequiredService<ISchemaMigrator>().MigrateAsync(CancellationToken.None);
await host.StopAsync();
return 0;
