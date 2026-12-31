using System.Net;
using System.Text.Json;
using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// Whoever needs what somebody else is changing waits for a while and no longer: they are told to come back, and what they
/// asked for works once it is free.
/// </summary>
[ClassDataSource<ImpatientApp>(Shared = SharedType.PerClass)]
[NotInParallel(nameof(WaitedTooLongTests))]
public sealed class WaitedTooLongTests(ImpatientApp app)
{
    /// <summary>Far more than the host waits, and far less than a command may take.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

    private static readonly object Sprocket = new
    {
        name = "Sprocket",
        parts = new[] { new { name = "Bolt", quantity = 4 } },
    };

    [Test]
    public async Task ChangeOfWhatSomebodyHolds_IsToldToComeBack_AndWorksOnceItIsFree()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        using var created = await client.PostOnceAsync("widgets", Sprocket);
        var id = await created.Content.ReadFromJsonAsync<Guid>();

        await using (await Rival.HoldAsync(app, $"SELECT 1 FROM widgets.widgets WHERE id = '{id}' FOR UPDATE"))
        {
            using var refused = await ArchiveAsync(client, id).WaitAsync(Patience);
            await IsToldToComeBackAsync(refused);
        }

        using var archived = await ArchiveAsync(client, id);
        await Assert.That(archived.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    /// <summary>It waits when it is saved, and it is PostgreSQL that says so: whoever retries knows it from a lost one.</summary>
    [Test]
    public async Task WorkThatWaitedInVain_IsNotRunAgain()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        var id = await client.AssembleAsync();
        var runs = 0;

        await using var rival = await Rival.HoldAsync(
            app,
            $"SELECT 1 FROM widgets.widgets WHERE id = '{id.Value}' FOR UPDATE"
        );
        var outcome = await client.ChangeWidgetAsync(id, widget =>
        {
            runs++;
            return widget.Archive(TimeProvider.System.GetUtcNow());
        });

        await Assert
            .That((outcome.Status, outcome.Error?.Code))
            .IsEqualTo((TriggerStatus.Failed, PlatformErrors.WaitedTooLongCode));
        await Assert.That(runs).IsEqualTo(1);
    }

    /// <summary>Nothing was done, so the same request, sent again with its key, does it.</summary>
    [Test]
    public async Task RequestWithAKey_ThatWaitedInVain_IsDoneWhenItIsSentAgain()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);

        await using (await Rival.HoldAsync(app, "LOCK TABLE widgets.widgets IN SHARE MODE"))
        {
            using var refused = await CreateAsync(client).WaitAsync(Patience);
            await IsToldToComeBackAsync(refused);
        }

        using var created = await CreateAsync(client);
        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    private static async Task IsToldToComeBackAsync(HttpResponseMessage refused)
    {
        using var problem = JsonDocument.Parse(await refused.Content.ReadAsStringAsync());
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.ServiceUnavailable);
        await Assert.That(refused.Headers.RetryAfter).IsNotNull();
        await Assert
            .That(problem.RootElement.GetProperty("code").GetString())
            .IsEqualTo(PlatformErrors.WaitedTooLongCode);
        await Assert.That(problem.RootElement.GetProperty("title").GetString()).IsEqualTo("This is taking too long");
    }

    private static Task<HttpResponseMessage> ArchiveAsync(HttpClient client, Guid id) =>
        client.PostAsync(new Uri($"widgets/{id}/archival", UriKind.Relative), content: null);

    private static async Task<HttpResponseMessage> CreateAsync(HttpClient client)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri("widgets", UriKind.Relative))
        {
            Content = JsonContent.Create(Sprocket),
        };
        request.Headers.Add("Idempotency-Key", "held");
        return await client.SendAsync(request);
    }

    /// <summary>Somebody else, who holds something until they are disposed.</summary>
    private sealed class Rival : IAsyncDisposable
    {
        private readonly NpgsqlConnection _connection;

        private Rival(string connectionString) => _connection = new(connectionString);

        public static async Task<Rival> HoldAsync(ImpatientApp app, string statement)
        {
            Rival rival = new(app.OwnerConnectionString);
            await rival._connection.OpenAsync();
            await rival._connection.BeginTransactionAsync();
#pragma warning disable CA2100 // Every caller writes the statement, with an id of its own at most.
            await using NpgsqlCommand hold = new(statement, rival._connection);
#pragma warning restore CA2100
            await hold.ExecuteNonQueryAsync();
            return rival;
        }

        public ValueTask DisposeAsync() => _connection.DisposeAsync();
    }
}
