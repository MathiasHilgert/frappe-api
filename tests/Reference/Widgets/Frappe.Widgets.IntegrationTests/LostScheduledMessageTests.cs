using Frappe.Platform.Messaging;
using Frappe.Platform.Scheduling;
using Frappe.Widgets.Application.Ledger.InspectWidget;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A scheduled message that was given up on, or that the stream lost, is sent again until somebody handles it.</summary>
[ClassDataSource<JobsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(JobsApp.Key)]
public sealed class LostScheduledMessageTests(JobsApp app)
{
    private const string Job = "platform.resend_lost_messages";
    private const string Subject = "frappe.widgets._internal.inspection.requested";
    private const string Consumer = "widgets-WidgetInspectionRequestedSubscriber";

    [Test]
    public async Task MessageGivenUpOn_IsSentAgain_AndHasOneEffect()
    {
        var tenant = await app.NewTenantAsync();
        var widget = await app.WidgetsClientFor(tenant).AssembleAsync();
        await FrappeApp.WaitUntilAsync(
            async () => (await app.LedgerAsync(tenant, widget.Value)).Length == 2,
            "the ledger of the new widget is written"
        );
        var id = await InsertAsync(tenant, widget.Value, due: "1 hour", published: "1 hour");
        app.LedgerFaults.FailNext(tenant, times: 1000);
        await app.Broker.PublishAsync(
            new WidgetInspectionRequested(widget.Value),
            new()
            {
                Id = id.ToString("D"),
                Source = "frappe.widgets",
                Type = Subject,
                Time = TimeProvider.System.GetUtcNow(),
                TenantId = tenant,
                CorrelationId = "c",
            }
        );
        await FrappeApp.WaitUntilAsync(
            async () => (await app.Broker.DeadLettersAsync("widgets", tenant)).Count == 1,
            "the message is given up on"
        );
        app.LedgerFaults.FailNext(tenant, times: 0);

        await RunAsync();

        await FrappeApp.WaitUntilAsync(
            async () => (await app.LedgerAsync(tenant, widget.Value)).Contains("inspected", StringComparer.Ordinal),
            "the message arrives again"
        );
        await RunAsync();
        await Assert.That(await SentAgainAsync(id)).IsTrue();
        await Assert
            .That((await app.LedgerAsync(tenant, widget.Value)).Count(kind => kind is "inspected"))
            .IsEqualTo(1);
    }

    [Test]
    [Arguments("20 minutes", "20 minutes", false, "it may still be retried")]
    [Arguments("25 hours", "25 hours", false, "it is too old")]
    [Arguments("-1 hours", "1 hour", false, "it is not due")]
    [Arguments("5 hours", "2 hours", false, "the wait grows with every attempt")]
    [Arguments("5 hours", "3 hours", true, "the wait after the last attempt is over")]
    public async Task Message_IsSentAgain_OnlyWhenItIsLost(string due, string published, bool again, string because)
    {
        var tenant = await app.NewTenantAsync();
        var id = await InsertAsync(tenant, Guid.CreateVersion7(), due, published);

        await RunAsync();

        await Assert.That(await SentAgainAsync(id)).IsEqualTo(again).Because(because);
    }

    [Test]
    public async Task HandledMessage_AndOneNobodyHandles_AreNotSentAgain()
    {
        var tenant = await app.NewTenantAsync();
        var handled = await InsertAsync(tenant, Guid.CreateVersion7(), "1 hour", "1 hour");
        await app.ExecuteAsOwnerAsync(
            $"INSERT INTO widgets.inbox_messages (consumer, message_id, tenant_id, processed_at) VALUES ('{Consumer}', '{handled}', '{tenant}', now())"
        );
        var retired = await InsertAsync(tenant, Guid.CreateVersion7(), "1 hour", "1 hour");
        await app.ExecuteAsOwnerAsync(
            $"UPDATE widgets.outbox_messages SET subject = 'frappe.widgets._internal.retired' WHERE id = '{retired}'"
        );

        await RunAsync();

        await Assert.That(await SentAgainAsync(handled)).IsFalse();
        await Assert.That(await SentAgainAsync(retired)).IsFalse();
    }

    /// <summary>The row of a scheduled message that the relay published a while ago.</summary>
    private async Task<Guid> InsertAsync(TenantId tenant, Guid widget, string due, string published)
    {
        var id = Guid.CreateVersion7();
        var payload = MessageJson.Serialize(new WidgetInspectionRequested(widget));
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO widgets.outbox_messages
              (id, tenant_id, subject, source, payload, occurred_at, correlation_id, deliver_at, published_at)
            VALUES ('{id}', '{tenant}', '{Subject}', 'frappe.widgets', '{payload}', now() - interval '2 days', 'c',
                    now() - interval '{due}', now() - interval '{published}')
            """
        );
        return id;
    }

    /// <summary>Whether it waits for the relay, or the relay has just published it.</summary>
    private Task<bool> SentAgainAsync(Guid id) =>
        app.ScalarAsOwnerAsync<bool>(
            $"SELECT coalesce(published_at > now() - interval '5 minutes', true) FROM widgets.outbox_messages WHERE id = '{id}'"
        );

    private async Task RunAsync()
    {
        var outcome = await app.Launcher.RunAsync(Job, TimeProvider.System.GetUtcNow(), CancellationToken.None);
        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
    }
}
