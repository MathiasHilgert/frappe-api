using System.Net;
using Frappe.Widgets.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

[ClassDataSource<PoolerApp>(Shared = SharedType.PerTestSession)]
public sealed class PoolerTests(PoolerApp app)
{
    private const int Rounds = 25;

    [Test]
    public async Task TwoTenants_InterleavedOnOneServerConnection_OnlyEverSeeTheirOwnRows()
    {
        TenantId[] tenants = [await app.NewTenantAsync(), await app.NewTenantAsync()];
        var clients = tenants.Select(tenant => app.WidgetsClientFor(tenant)).ToArray();
        await clients[0].AssembleAsync("Only one");
        await clients[1].AssembleAsync("One of two");
        await clients[1].AssembleAsync("Two of two");

        var reads = await Task.WhenAll(
            Enumerable
                .Range(0, Rounds * 2)
                .Select(async round => (Tenant: round % 2, Seen: await ReadAsync(clients[round % 2])))
        );

        await Assert.That(reads.Select(read => read.Seen.Backend).Distinct()).HasSingleItem();
        await Assert.That(reads.Where(read => read.Tenant == 0).All(read => read.Seen.Rows == 1)).IsTrue();
        await Assert.That(reads.Where(read => read.Tenant == 1).All(read => read.Seen.Rows == 2)).IsTrue();
    }

    [Test]
    public async Task ConsecutiveReads_WithNoCommandAround_SeeOnlyTheCallersTenant()
    {
        var owner = app.WidgetsClientFor(await app.NewTenantAsync());
        var other = app.WidgetsClientFor(await app.NewTenantAsync());
        await owner.AssembleAsync();

        var first = await ReadAsync(other);
        var second = await ReadAsync(other);
        var own = await ReadAsync(owner);

        await Assert.That((first.Rows, second.Rows, own.Rows)).IsEqualTo((0, 0, 1));
    }

    [Test]
    public async Task ServerConnection_KeepsNothingOfTheTenantThatUsedIt()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        await client.AssembleAsync();
        var (tenantBackend, own) = await ReadAsync(client);

        // Whoever comes next on the same server connection and names no tenant.
        await using var next = await app.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
        await using var command = new NpgsqlCommand(
            "SELECT pg_backend_pid(), coalesce(current_setting('app.tenant_id', true), ''), (SELECT count(*) FROM widgets.widgets)",
            next
        );
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();

        await Assert.That(own).IsEqualTo(1);
        await Assert.That(reader.GetInt32(0)).IsEqualTo(tenantBackend);
        await Assert.That(reader.GetString(1)).IsEmpty();
        await Assert.That(reader.GetInt64(2)).IsEqualTo(0);
    }

    [Test]
    public async Task RequestWithAnIdempotencyKey_NeverHoldsOneConnectionWhileItWaitsForAnother()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);

        // The pooler has one server connection: a request that needs two at once waits for itself.
        using var response = await client
            .PostOnceAsync("widgets", new { name = "Sprocket", parts = new[] { new { name = "Bolt", quantity = 4 } } })
            .WaitAsync(TimeSpan.FromSeconds(10));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task HandlerThatReadsAFeatureFlag_UsesOnlyTheConnectionItHas()
    {
        var tenant = await app.NewTenantAsync();
        await app.SetFeatureAsync(tenant, "widgets.widget-photos");
        var widget = await app.WidgetsClientFor(tenant).AssembleAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);

        using var response = await client
            .PutAsJsonAsync(
                new Uri($"widgets/{widget.Value}/photo", UriKind.Relative),
                new { pictureId = Guid.NewGuid() }
            )
            .WaitAsync(TimeSpan.FromSeconds(10));

        await Assert.That(response.IsSuccessStatusCode).IsTrue();
    }

    /// <summary>Reads with the query filters off: only the policy of the database stands between the tenants.</summary>
    private static async Task<(int Backend, int Rows)> ReadAsync(FrappeClient client)
    {
        (int Backend, int Rows) seen = default;
        await client.ReadAsync(
            async (services, token) =>
            {
                var context = services.GetRequiredService<WidgetsDbContext>();
                var backend = await context
                    .Database.SqlQuery<int>($"SELECT pg_backend_pid() AS \"Value\"")
                    .SingleAsync(token);
                seen = (backend, await context.Widgets.IgnoreQueryFilters().CountAsync(token));
                return Result.Success;
            }
        );
        return seen;
    }
}
