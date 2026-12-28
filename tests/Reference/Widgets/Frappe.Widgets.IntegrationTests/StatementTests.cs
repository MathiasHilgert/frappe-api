using System.Net;
using Frappe.Widgets.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// What each route asks the database is a number that a test holds: one more is a decision, and never a surprise. And
/// what it asks goes through an index.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class StatementTests(WidgetsApp app)
{
    [Test]
    [Arguments("GET", "widgets/{id}", 1)]
    [Arguments("GET", "widgets?limit=5", 1)]
    [Arguments("GET", "widgets/inventory?limit=5", 2)]
    [Arguments("POST", "widgets/{id}/archival", 2)]
    public async Task Route_AsksTheDatabase_NoMoreThanItSays(string method, string route, int statements)
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        using HttpRequestMessage request = new(
            new(method),
            route.Replace("{id}", id.Value.ToString("D"), StringComparison.Ordinal)
        );
        using var recorder = new StatementRecorder();

        using var response = await client.SendAsync(request);

        await Assert.That(response.IsSuccessStatusCode).IsTrue();
        await Assert.That(recorder.Statements).Count().IsEqualTo(statements);
    }

    [Test]
    public async Task Route_ReadsEachTable_ByAnIndex()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        using var recorder = new StatementRecorder();

        using var response = await client.GetAsync(new Uri($"widgets/{id.Value}", UriKind.Relative));

        var reads = await app.ReadsOfAsync(tenant, recorder.Statements.Single());
        await Assert.That(reads.Select(read => read.Table)).IsEquivalentTo(["widgets.widgets", "widgets.widget_parts"]);
        await Assert.That(reads.Where(read => read.IsWhole)).IsEmpty();
    }

    [Test]
    public async Task ColumnNobodyIndexed_IsReadWhole_AndTheTestSeesIt()
    {
        var tenant = await app.NewTenantAsync();
        using var recorder = new StatementRecorder();
        await app.WidgetsClientFor(tenant)
            .ReadAsync(
                async (services, token) =>
                {
                    var context = services.GetRequiredService<WidgetsDbContext>();
                    await context
                        .Database.SqlQuery<Guid>($"SELECT id FROM widgets.ledger_entries WHERE kind = {"assembled"}")
                        .ToListAsync(token);
                    return Result.Success;
                }
            );

        var reads = await app.ReadsOfAsync(tenant, recorder.Statements.Single());

        await Assert.That(reads.Single().Table).IsEqualTo("widgets.ledger_entries");
        await Assert.That(reads.Single().IsWhole).IsTrue();
    }

    /// <summary>A number that depends on what else runs would be raised until it says nothing.</summary>
    [Test]
    public async Task WorkOfAnotherTest_AndOfAConsumer_IsNotCounted()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        Task<HttpResponseMessage> other;
        using var recorder = new StatementRecorder();
        using (ExecutionContext.SuppressFlow())
            other = Task.Run(() => client.GetAsync(new Uri("widgets?limit=5", UriKind.Relative)));
        using var ofAnother = await other;

        var before = recorder.Statements.Count;
        using var created = await client.PostOnceAsync(
            "widgets",
            new { name = "Sprocket", parts = new[] { new { name = "Bolt", quantity = 4 } } }
        );
        var id = Guid.Parse(created.Headers.Location!.OriginalString.Split('/')[^1]);
        await FrappeApp.WaitUntilAsync(
            async () => (await app.LedgerAsync(tenant, id)).Length > 0,
            "a consumer writes the ledger"
        );

        await Assert.That(ofAnother.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(before).IsEqualTo(0);
        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(recorder.Statements).Count().IsEqualTo(2);
    }

    [Test]
    public async Task ModuleThatQueriesTheSchemaOfAnother_FailsWhateverTestRunsIt()
    {
        var tenant = await app.NewTenantAsync();

        var failure = await Assert
            .That(async () =>
                await app.WidgetsClientFor(tenant)
                    .ReadAsync(
                        async (services, token) =>
                        {
                            var context = services.GetRequiredService<WidgetsDbContext>();
                            await context
                                .Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM translations.requests")
                                .SingleAsync(token);
                            return Result.Success;
                        }
                    )
            )
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("'widgets'").And.Contains("'translations'");
    }
}
