using Frappe.Platform.Messaging;
using Frappe.Platform.Messaging.Nats;
using Frappe.Widgets.Application.Ledger.InspectWidget;
using Frappe.Widgets.Application.Ledger.RequestInspection;
using Frappe.Widgets.Application.Widgets.ArchiveWidget;
using Frappe.Widgets.Contracts.Commands;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using TUnit.Assertions.Enums;

namespace Frappe.Widgets.IntegrationTests;

[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class MessagingTests(WidgetsApp app)
{
    private const string Assembled = "frappe.widgets.widget.assembled.v1";
    private const string StatusChanged = "frappe.widgets.widget.status_changed.v1";
    private const string ArchiveCommand = "frappe.widgets.widget.archive.v1";
    private const string InspectionRequested = "frappe.widgets._internal.inspection.requested";
    private const string AssembledConsumer = "widgets-WidgetAssembledSubscriber";
    private const string StatusConsumer = "widgets-WidgetStatusChangedSubscriber";
    private const string ArchiveConsumer = "widgets-ArchiveWidgetSubscriber";
    private const string InspectionConsumer = "widgets-WidgetInspectionRequestedSubscriber";

    [Test]
    public async Task AssembledWidget_ReachesItsSubscribersThroughOutboxAndStream_ExactlyOnce()
    {
        var tenant = await app.NewTenantAsync();
        var other = await app.NewTenantAsync();

        var id = await app.WidgetsClientFor(tenant).AssembleAsync();

        await WaitForLedgerAsync(tenant, id.Value, "assembled", "status:active");
        await SettleAsync(AssembledConsumer, StatusConsumer);
        await Assert
            .That(await app.LedgerAsync(tenant, id.Value))
            .IsEquivalentTo(["assembled", "status:active"], CollectionOrdering.Matching);
        await Assert.That(await app.LedgerAsync(other, id.Value)).IsEmpty();

        // The relay marks a row after the stream has it, in the transaction that claimed the whole batch, so the
        // effect can be visible a moment before the mark is.
        await FrappeApp.WaitUntilAsync(
            async () => await OutboxAsync<long>(tenant, "count(*) FILTER (WHERE published_at IS NULL)") == 0,
            "the relay marks every row as published"
        );
        await Assert.That(await OutboxAsync<long>(tenant, "count(*)")).IsEqualTo(2);
    }

    [Test]
    [Arguments(false, true)]
    [Arguments(true, false)]
    public async Task Server_RefusesAClientWithoutTheNKeyOrWithoutTls(bool withKey, bool withTls)
    {
        var accepted = await app.Broker.AcceptsAsync(withKey, withTls);

        await Assert.That(accepted).IsFalse();
        await Assert.That(await app.Broker.AcceptsAsync(withKey: true, withTls: true)).IsTrue();
    }

    [Test]
    public async Task Outbox_IsReadableWithNoTenant_WhileTenantTablesStayDenied()
    {
        var tenant = await app.NewTenantAsync();
        await app.WidgetsClientFor(tenant).AssembleAsync();

        // What the relay sees: it runs as the runtime role with no tenant set.
        var outbox = await app.ScalarAsRuntimeAsync<long>(
            tenant: null,
            $"SELECT count(*) FROM widgets.outbox_messages WHERE tenant_id = '{tenant}'"
        );
        var widgets = await app.ScalarAsRuntimeAsync<long>(tenant: null, "SELECT count(*) FROM widgets.widgets");

        await Assert.That(outbox).IsEqualTo(2);
        await Assert.That(widgets).IsEqualTo(0);
    }

    [Test]
    public async Task FailedCommand_WritesNothingToTheOutbox()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        await client.AssembleAsync("Twin");

        var outcome = await client.SendAsync<AssembleWidget, Result<WidgetId>>(
            new(WidgetsClient.Name("Twin"), [Draft()])
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(await OutboxAsync<long>(tenant, "count(*)")).IsEqualTo(2);
    }

    [Test]
    public async Task Envelope_CarriesTheCommittedAggregateVersionAndWhereItCameFrom()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();
        await client.SendAsync<ArchiveWidget, Result>(new(id));

        var assembled = $"subject = '{Assembled}'";
        var archived = $"subject = '{StatusChanged}' AND aggregate_version = 2";

        await Assert
            .That(await OutboxAsync<string>(tenant, "max(aggregate_id)", assembled))
            .IsEqualTo(id.Value.ToString("D"));
        await Assert.That(await OutboxAsync<long>(tenant, "max(aggregate_version)", assembled)).IsEqualTo(1);
        await Assert.That(await OutboxAsync<string>(tenant, "max(source)", assembled)).IsEqualTo("frappe.widgets");
        await Assert.That(await OutboxAsync<long>(tenant, "count(*)", archived)).IsEqualTo(1);
        await Assert.That(await OutboxAsync<string>(tenant, "max(payload)", assembled)).DoesNotContain("version");
    }

    [Test]
    public async Task AggregateDeletedInTheUnitOfWorkThatChangedIt_StillPublishesWhatItRaised()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();
        using MetricRecorder counted = new("frappe.widgets.widget.archived");

        var outcome = await client.ChangeAsync(
            async (services, token) =>
            {
                var widgets = services.GetRequiredService<WidgetsDbContext>().Widgets;
                var widget = await widgets.SingleAsync(one => one.Id == id, token);
                var archived = widget.Archive(TimeProvider.System.GetUtcNow());
                widgets.Remove(widget);
                return archived;
            }
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert
            .That(await app.ScalarAsOwnerAsync<long>($"SELECT count(*) FROM widgets.widgets WHERE id = '{id.Value}'"))
            .IsEqualTo(0);

        // The deletion is the last change of the aggregate: its events carry the version after the stored one.
        var archivedEvent = $"subject = '{StatusChanged}' AND aggregate_id = '{id.Value}' AND aggregate_version = 2";
        await Assert.That(await OutboxAsync<long>(tenant, "count(*)", archivedEvent)).IsEqualTo(1);
        await Assert
            .That(await OutboxAsync<string>(tenant, "max(payload)", archivedEvent))
            .Contains(WidgetArchivedPublisher.Status);

        // And it is counted, like any event of a change that committed.
        await Assert.That(counted.Measurements.Count).IsEqualTo(1);
    }

    [Test]
    public async Task MessagesSentByAHandler_ReachTheirSubscribers_AndWhatTheyCauseNamesThem()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();

        var outcome = await client.SendAsync<RequestInspection, Result>(new(id, ThenArchive: true));

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await WaitForLedgerAsync(tenant, id.Value, "assembled", "inspected", "status:active", "status:archived");
        var command = await OutboxAsync<Guid>(tenant, "max(id::text)::uuid", $"subject = '{ArchiveCommand}'");
        var caused = $"subject = '{StatusChanged}' AND aggregate_version = 2";
        await Assert
            .That(await OutboxAsync<string>(tenant, "max(causation_id)", caused))
            .IsEqualTo(command.ToString("D"));
        await Assert
            .That(await OutboxAsync<string>(tenant, "max(correlation_id)", caused))
            .IsEqualTo(await OutboxAsync<string>(tenant, "max(correlation_id)", $"subject = '{ArchiveCommand}'"));
    }

    [Test]
    public async Task SameMessageDeliveredTwice_HasOneEffect_WhateverTheStreamLetThrough()
    {
        var tenant = await app.NewTenantAsync();
        var widget = Guid.CreateVersion7();
        var envelope = Envelope(tenant, Assembled);
        var payload = new WidgetAssembledV1(widget, "Twice", 1, TimeProvider.System.GetUtcNow());

        // Published by hand with no deduplication id, so the stream keeps both copies and the inbox has to decide.
        await app.Broker.PublishAsync(payload, envelope);
        await app.Broker.PublishAsync(payload, envelope);

        await WaitForLedgerAsync(tenant, widget, "assembled");
        await SettleAsync(AssembledConsumer);
        await Assert
            .That(await app.LedgerAsync(tenant, widget))
            .IsEquivalentTo(["assembled"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task DomainError_IsTerminatedOnTheFirstDelivery_AndDeadLetteredWithItsCode()
    {
        var tenant = await app.NewTenantAsync();
        var widget = Guid.CreateVersion7();

        await app.Broker.PublishAsync(new WidgetInspectionRequested(widget), Envelope(tenant, InspectionRequested));

        var letter = (await WaitForDeadLettersAsync(tenant, 1))[0];
        await Assert.That(letter.Headers[DeadLetterHeaders.ErrorCode]).IsEqualTo(WidgetErrors.NotFoundCode);
        await Assert.That(letter.Headers[DeadLetterHeaders.Deliveries]).IsEqualTo("1");
        await Assert.That(letter.Headers[DeadLetterHeaders.Consumer]).IsEqualTo(InspectionConsumer);
        await Assert.That(letter.Headers[DeadLetterHeaders.Subject]).IsEqualTo(InspectionRequested);
        await Assert.That(letter.Payload).Contains(widget.ToString("D"));
        await Assert.That(await app.LedgerAsync(tenant, widget)).IsEmpty();
    }

    [Test]
    public async Task CodeDeclaredRetryable_IsRetriedTheWholeSchedule_ThenDeadLetteredWithItsCode()
    {
        var tenant = await app.NewTenantAsync();

        // The archive subscriber retries "not found": the command may arrive before its widget does.
        await app.Broker.PublishAsync(new ArchiveWidgetV1(Guid.CreateVersion7()), Envelope(tenant, ArchiveCommand));

        var letter = (await WaitForDeadLettersAsync(tenant, 1))[0];
        await Assert.That(letter.Headers[DeadLetterHeaders.ErrorCode]).IsEqualTo(WidgetErrors.NotFoundCode);
        await Assert.That(letter.Headers[DeadLetterHeaders.Deliveries]).IsEqualTo("6");
    }

    [Test]
    public async Task UnexpectedException_IsRetried_AndTheMessageSucceedsOnceTheFaultIsGone()
    {
        var tenant = await app.NewTenantAsync();
        app.LedgerFaults.FailNext(tenant, times: 3);

        var id = await app.WidgetsClientFor(tenant).AssembleAsync();

        await WaitForLedgerAsync(tenant, id.Value, "assembled", "status:active");
        await SettleAsync(AssembledConsumer, StatusConsumer);
        await Assert
            .That(await app.LedgerAsync(tenant, id.Value))
            .IsEquivalentTo(["assembled", "status:active"], CollectionOrdering.Matching);
        await Assert.That(await app.Broker.DeadLettersAsync("widgets", tenant)).IsEmpty();
    }

    [Test]
    public async Task UnexpectedException_OnEveryDelivery_DeadLettersAfterSixDeliveries()
    {
        var tenant = await app.NewTenantAsync();
        app.LedgerFaults.FailNext(tenant, times: 1000);

        var id = await app.WidgetsClientFor(tenant).AssembleAsync();

        var letters = await WaitForDeadLettersAsync(tenant, 2);
        await Assert
            .That(
                letters.Select(letter => letter.Headers[DeadLetterHeaders.ErrorCode]).Distinct(StringComparer.Ordinal)
            )
            .IsEquivalentTo([MessagingErrorCodes.UnexpectedException]);
        await Assert
            .That(
                letters.Select(letter => letter.Headers[DeadLetterHeaders.Deliveries]).Distinct(StringComparer.Ordinal)
            )
            .IsEquivalentTo(["6"]);
        await Assert.That(await app.LedgerAsync(tenant, id.Value)).IsEmpty();
    }

    [Test]
    public async Task CodeDeclaredAlreadyHandled_IsAcknowledgedAndRecorded_NotDeadLettered()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();
        await client.SendAsync<ArchiveWidget, Result>(new(id));
        var envelope = Envelope(tenant, ArchiveCommand);

        await app.Broker.PublishAsync(new ArchiveWidgetV1(id.Value), envelope);

        await FrappeApp.WaitUntilAsync(
            async () => await InboxAsync(envelope.Id) == 1,
            "the archive command is recorded in the inbox"
        );
        await SettleAsync(ArchiveConsumer);
        await Assert.That(await app.Broker.DeadLettersAsync("widgets", tenant)).IsEmpty();
        await Assert.That(await OutboxAsync<long>(tenant, "count(*)", $"subject = '{StatusChanged}'")).IsEqualTo(2);
    }

    [Test]
    public async Task LatestStateOnly_DropsAnOlderSnapshot_ButProcessesEqualReplayedAndUnversionedOnes()
    {
        var tenant = await app.NewTenantAsync();
        var widget = Guid.CreateVersion7();

        async Task SnapshotAsync(string status, long? version, bool replay = false)
        {
            var envelope = Envelope(tenant, StatusChanged) with
            {
                AggregateId = widget.ToString("D"),
                AggregateVersion = version,
            };
            await app.Broker.PublishAsync(
                new WidgetStatusChangedV1(widget, status, TimeProvider.System.GetUtcNow()),
                envelope,
                headers =>
                {
                    if (replay)
                        headers[MessageHeaders.Replay] = "true";
                }
            );
            await FrappeApp.WaitUntilAsync(
                async () => await InboxAsync(envelope.Id) == 1,
                $"the snapshot '{status}' is handled"
            );
        }

        await SnapshotAsync("third", version: 3);
        await SnapshotAsync("second-arrives-late", version: 2);
        await SnapshotAsync("third-again", version: 3);
        await SnapshotAsync("first-replayed", version: 1, replay: true);
        await SnapshotAsync("unversioned", version: null);

        await Assert
            .That(await app.LedgerAsync(tenant, widget))
            .IsEquivalentTo(
                ["status:first-replayed", "status:third", "status:third-again", "status:unversioned"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task OutboxRowMissingARequiredAttribute_IsRefusedByTheRelay_AndNeverPublished()
    {
        var id = Guid.CreateVersion7();
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO widgets.outbox_messages (id, tenant_id, subject, source, payload, occurred_at, correlation_id)
            VALUES ('{id}', NULL, '{Assembled}', 'frappe.widgets', '{"{}"}', now(), 'by-hand')
            """
        );

        await FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<string>($"SELECT error FROM widgets.outbox_messages WHERE id = '{id}'")
                    is not null,
            "the relay refuses the row"
        );

        var row = await app.ScalarAsOwnerAsync<string>(
            $"SELECT error || '|' || coalesce(published_at::text, 'unpublished') FROM widgets.outbox_messages WHERE id = '{id}'"
        );
        await Assert.That(row).Contains(MessageHeaders.TenantId);
        await Assert.That(row).EndsWith("|unpublished");
    }

    private static WidgetPartDraft Draft() => new(WidgetsClient.Name("Bolt"), Quantity.Create(1).Value);

    private static MessageEnvelope Envelope(TenantId tenant, string subject) =>
        new()
        {
            Id = Guid.CreateVersion7().ToString("D"),
            Source = "frappe.widgets",
            Type = subject,
            Time = TimeProvider.System.GetUtcNow(),
            TenantId = tenant,
            CorrelationId = Guid.CreateVersion7().ToString("N"),
        };

    private Task WaitForLedgerAsync(TenantId tenant, Guid widget, params string[] kinds) =>
        FrappeApp.WaitUntilAsync(
            async () => kinds.All((await app.LedgerAsync(tenant, widget)).Contains),
            $"the ledger of {widget} holds {string.Join(", ", kinds)}"
        );

    private async Task<IReadOnlyList<DeadLetter>> WaitForDeadLettersAsync(TenantId tenant, int count)
    {
        await FrappeApp.WaitUntilAsync(
            async () => (await app.Broker.DeadLettersAsync("widgets", tenant)).Count >= count,
            $"{count} dead letters arrive"
        );
        return await app.Broker.DeadLettersAsync("widgets", tenant);
    }

    private async Task SettleAsync(params string[] consumers)
    {
        foreach (var consumer in consumers)
            await FrappeApp.WaitUntilAsync(
                () => app.Broker.IsSettledAsync("widgets", consumer),
                $"{consumer} has nothing left to deliver"
            );
    }

    private Task<T?> OutboxAsync<T>(TenantId tenant, string select, string where = "true") =>
        app.ScalarAsOwnerAsync<T>(
            $"SELECT {select} FROM widgets.outbox_messages WHERE tenant_id = '{tenant}' AND {where}"
        );

    private async Task<long> InboxAsync(string messageId) =>
        await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM widgets.inbox_messages WHERE message_id = '{messageId}'"
        );
}
