using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A host that is given few connections, and that signs them so they can be told from the others.</summary>
public sealed class BudgetApp : WidgetsApp
{
    public const int Most = 17;

    private const string Signature = "frappe-budget";

    protected override bool RunsMessaging => false;

    public async Task<long> CountConnectionsAsync()
    {
        await using var connection = new NpgsqlConnection(OwnerConnectionString);
        await connection.OpenAsync();
        await using var count = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE application_name = $1",
            connection
        );
        count.Parameters.Add(new() { Value = Signature });
        return (long)(await count.ExecuteScalarAsync())!;
    }

    protected override Task PrepareAsync(IDictionary<string, string?> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings["Persistence:MaxConnections"] = $"{Most}";
        settings["Persistence:ConnectionString"] = new NpgsqlConnectionStringBuilder(RuntimeConnectionString)
        {
            ApplicationName = Signature,
        }.ConnectionString;
        return Task.CompletedTask;
    }
}
