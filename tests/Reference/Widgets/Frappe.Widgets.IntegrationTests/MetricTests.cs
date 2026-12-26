using Frappe.Platform.Messaging;
using Frappe.Widgets.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A domain event marked <c>[Metric]</c> is counted once, when its change is a fact.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class MetricTests(WidgetsApp app)
{
    private const string Assembled = "frappe.widgets.widget.assembled";

    [Test]
    public async Task CommittedChange_IsCountedOnce_WithItsBoundedLabels()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        using MetricRecorder recorder = new(Assembled);

        await client.AssembleAsync("Compound", parts: 2);
        await client.AssembleAsync("Simple", parts: 1);

        await Assert.That(recorder.Measurements.Select(one => one.Value)).IsEquivalentTo([1d, 1d]);
        await Assert
            .That(recorder.Measurements.Select(one => one.Labels["size"]))
            .IsEquivalentTo(["compound", "simple"]);
        await Assert
            .That(recorder.Measurements.SelectMany(one => one.Labels.Keys).Distinct(StringComparer.Ordinal))
            .IsEquivalentTo(["size"]);
    }

    [Test]
    public async Task FailedHandler_IsNotCounted()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        using MetricRecorder recorder = new(Assembled);

        var outcome = await client.ChangeAsync(
            (services, _) =>
            {
                Add(services, "Never");
                return ValueTask.FromResult<Result>(WidgetErrors.NoParts);
            }
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(recorder.Measurements).IsEmpty();
    }

    [Test]
    public async Task ChangeTheDatabaseRefuses_IsNotCounted()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        await client.AssembleAsync("Taken");
        using MetricRecorder recorder = new(Assembled);

        var outcome = await client.ChangeAsync(
            (services, _) =>
            {
                Add(services, "Taken");
                return ValueTask.FromResult(Result.Success);
            }
        );

        await Assert.That(outcome.Error).IsEqualTo(WidgetErrors.NameTaken);
        await Assert.That(recorder.Measurements).IsEmpty();
    }

    [Test]
    public async Task ChangeThatIsSavedButNotCommitted_IsNotCounted()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        using MetricRecorder recorder = new(Assembled);

        // A deferred constraint is checked by the commit, after everything was saved.
        await Assert
            .That(async () =>
                await client.ChangeAsync(
                    async (services, token) =>
                    {
                        Add(services, "Almost");
#pragma warning disable RS0030 // A constraint of a table of this connection alone.
                        await services
                            .GetRequiredService<WidgetsDbContext>()
                            .Database.ExecuteSqlAsync(
                                $"""
                                CREATE TEMP TABLE twice (id int UNIQUE DEFERRABLE INITIALLY DEFERRED);
                                INSERT INTO twice VALUES (1), (1);
                                """,
                                token
                            );
#pragma warning restore RS0030
                        return Result.Success;
                    }
                )
            )
            .Throws<PostgresException>();

        await Assert.That(recorder.Measurements).IsEmpty();
        await Assert
            .That(await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM widgets.widgets"))
            .IsEqualTo(0);
    }

    [Test]
    public async Task Trigger_IsMeasuredByMessage_AndOnlyOurFailuresAreFaults()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        using MetricRecorder recorder = new("frappe.platform.trigger.runs");

        await client.GetAsync(new WidgetId(Guid.CreateVersion7()));
        await client.ChangeAsync((_, _) => ValueTask.FromResult<Result>(Error.Unavailable("widgets.x.down", "Down.")));

        await Assert
            .That(recorder.Measurements.Select(one => one.Labels["frappe.trigger.message"]))
            .IsEquivalentTo(["GetWidget", "AssembleWidget"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert
            .That(recorder.Measurements.Select(one => one.Labels["frappe.trigger.fault"]))
            .IsEquivalentTo(["false", "true"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(recorder.Measurements[0].Labels["frappe.trigger.module"]).IsEqualTo("widgets");
    }

    /// <summary>Whoever watches denials sees the ones a handler decides too.</summary>
    [Test]
    public async Task RefusalOfAHandler_IsMeasuredAsAnyOther()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        using MetricRecorder recorder = new("frappe.platform.trigger.runs");

        await client.ReadAsync((_, _) => ValueTask.FromResult<Result>(Error.Forbidden("widgets.x.part", "Not that.")));

        await Assert.That(recorder.Measurements.Single().Labels["frappe.trigger.outcome"]).IsEqualTo("Forbidden");
        await Assert.That(recorder.Measurements.Single().Labels["frappe.trigger.fault"]).IsEqualTo("false");
    }

    [Test]
    public async Task RefusedMessage_IsCounted_AndDoesNotMakeTheOutboxLookOld()
    {
        var tenant = await app.NewTenantAsync();
        using MetricRecorder refused = new("frappe.platform.outbox.refused", everywhere: true);

        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO widgets.outbox_messages
              (id, tenant_id, subject, source, payload, occurred_at, correlation_id, error)
            VALUES (gen_random_uuid(), '{tenant}', 'frappe.widgets.x', 'test', 'x', now() - interval '3 hours', 'c', 'refused')
            """
        );

        await FrappeApp.WaitUntilAsync(
            () => Task.FromResult(refused.Measurements.Any(one => one.Value > 0)),
            "the refused message is counted"
        );
        var backlog = await app
            .Services.GetRequiredService<IOutboxStore>()
            .BacklogAsync("widgets", CancellationToken.None);
        await Assert.That(backlog.Refused).IsGreaterThanOrEqualTo(1);
        await Assert
            .That(backlog.OldestWaiting ?? DateTimeOffset.MaxValue)
            .IsGreaterThan(TimeProvider.System.GetUtcNow().AddHours(-1));
        await app.ExecuteAsOwnerAsync($"DELETE FROM widgets.outbox_messages WHERE tenant_id = '{tenant}'");
    }

    private static void Add(IServiceProvider services, string name) =>
        services
            .GetRequiredService<IWidgetRepository>()
            .Add(
                Widget
                    .Assemble(
                        WidgetsClient.Name(name),
                        [new WidgetPartDraft(WidgetsClient.Name("Bolt"), Quantity.Create(1).Value)],
                        TimeProvider.System.GetUtcNow()
                    )
                    .Value
            );
}
