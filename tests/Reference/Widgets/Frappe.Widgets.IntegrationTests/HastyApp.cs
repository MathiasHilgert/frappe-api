using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A host that gives up on what it sent to the database after one second, long before a statement has to end.</summary>
public sealed class HastyApp : WidgetsApp
{
    protected override bool RunsMessaging => false;

    protected override Task PrepareAsync(IDictionary<string, string?> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings["Persistence:ConnectionString"] = new NpgsqlConnectionStringBuilder(RuntimeConnectionString)
        {
            CommandTimeout = 1,
        }.ConnectionString;
        return Task.CompletedTask;
    }
}
