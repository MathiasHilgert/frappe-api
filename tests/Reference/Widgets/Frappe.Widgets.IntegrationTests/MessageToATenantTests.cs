using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Application.Ledger.InspectWidget;
using Frappe.Widgets.Application.Materials.RepriceMaterial;
using Frappe.Widgets.Application.Technicians.NameBackup;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A global job sees no business data: it tells each business what is due, and each does its own part.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class MessageToATenantTests(WidgetsApp app)
{
    [Test]
    public async Task WorkOfNoTenant_TellsEachOne_AndEachHandlesItsOwn()
    {
        var (first, second) = (await app.NewTenantAsync(), await app.NewTenantAsync());
        var mine = await app.WidgetsClientFor(first).AssembleAsync("Mine");
        var theirs = await app.WidgetsClientFor(second).AssembleAsync("Theirs");

        var outcome = await SendAsync(sender =>
        {
            sender.SendTo(first, new WidgetInspectionRequested(mine.Value));
            sender.SendTo(second, new WidgetInspectionRequested(theirs.Value));
        });

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        foreach (var (tenant, widget) in new[] { (first, mine), (second, theirs) })
        {
            await FrappeApp.WaitUntilAsync(
                async () => (await app.LedgerAsync(tenant, widget.Value)).Contains("inspected", StringComparer.Ordinal),
                "each business inspects its own widget"
            );
        }
    }

    [Test]
    public async Task WorkThatFails_TellsNobody()
    {
        var tenant = await app.NewTenantAsync();

        var outcome = await SendAsync(
            sender => sender.SendTo(tenant, new WidgetInspectionRequested(Guid.CreateVersion7())),
            WidgetErrors.NameTaken
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM widgets.outbox_messages WHERE tenant_id = '{tenant}'"
                )
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task GlobalMessage_IsNeverSentToATenant()
    {
        var tenant = await app.NewTenantAsync();

        var act = async () =>
            await SendAsync(sender =>
                sender.SendTo(tenant, new BackupNamedNotification(Guid.CreateVersion7(), Guid.CreateVersion7()))
            );

        var failure = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(failure!.Message).Contains("runs in none");
    }

    private ValueTask<TriggerOutcome<Result>> SendAsync(Action<IMessageSender> send, Error? error = null) =>
        app.SystemInNoTenant()
            .RunAsync<RepriceMaterial, ICommandHandler<RepriceMaterial, Result>, Result>(
                (services, _) =>
                {
                    send(services.GetRequiredService<IMessageSender>());
                    return ValueTask.FromResult(error is null ? Result.Success : Result.Failure(error));
                }
            );
}
