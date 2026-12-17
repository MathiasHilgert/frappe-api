using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// The runtime behind a real PgBouncer in transaction mode with one server connection: whatever one transaction
/// leaves behind in the session, the next one finds, whoever's it is.
/// </summary>
public sealed class PoolerApp : WidgetsApp, IAsyncDisposable
{
    private const int Port = 5432;

    private IContainer? _pooler;

    protected override bool RunsMessaging => false;

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        await DisposeAsync();
        if (_pooler is not null)
            await _pooler.DisposeAsync();
    }

    protected override async Task PrepareAsync(IDictionary<string, string?> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        NpgsqlConnectionStringBuilder direct = new(RuntimeConnectionString);
        _pooler = new ContainerBuilder("edoburu/pgbouncer:v1.26.1-p1")
            .WithEnvironment("DB_HOST", PostgresAddress)
            .WithEnvironment("DB_USER", direct.Username)
            .WithEnvironment("DB_PASSWORD", direct.Password)
            .WithEnvironment("AUTH_TYPE", "scram-sha-256")
            .WithEnvironment("POOL_MODE", "transaction")
            .WithEnvironment("DEFAULT_POOL_SIZE", "1")
            .WithPortBinding(Port, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("process up"))
            .Build();
        await _pooler.StartAsync();
        settings["Persistence:ConnectionString"] = new NpgsqlConnectionStringBuilder(direct.ConnectionString)
        {
            Host = _pooler.Hostname,
            Port = _pooler.GetMappedPublicPort(Port),
            MaxAutoPrepare = 0,
            NoResetOnClose = true,
        }.ConnectionString;
    }
}
