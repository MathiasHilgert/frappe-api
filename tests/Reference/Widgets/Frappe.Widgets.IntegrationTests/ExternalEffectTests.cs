using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Application.Calibrations.RunCalibration;
using Frappe.Widgets.Application.Ledger.InspectWidget;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A handler with an external effect opens several units of work in one scope: each stands on its own.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class ExternalEffectTests(WidgetsApp app)
{
    [Test]
    public async Task MessageOfAUnitOfWorkThatFailed_IsNotSentByTheNextOne()
    {
        var tenant = await app.NewTenantAsync();
        var discarded = Guid.CreateVersion7();
        var kept = Guid.CreateVersion7();

        var outcome = await app.SystemFor(tenant)
            .RunAsync<RunCalibration, ICommandHandler<RunCalibration, Result>, Result>(
                async (services, token) =>
                {
                    var unitOfWork = services.GetRequiredService<IUnitOfWorkScope>();
                    var messages = services.GetRequiredService<IMessageSender>();

                    ValueTask<Result> SendAsync(Guid widget, Result result) =>
                        unitOfWork.RunAsync(
                            _ =>
                            {
                                messages.Send(new WidgetInspectionRequested(widget));
                                return ValueTask.FromResult(result);
                            },
                            writesInbox: false,
                            token
                        );

                    var failed = await SendAsync(discarded, WidgetErrors.NotFound(new WidgetId(discarded)));
                    return failed.IsFailure ? await SendAsync(kept, Result.Success) : failed;
                }
            );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(await SentAsync(tenant, kept)).IsEqualTo(1);
        await Assert.That(await SentAsync(tenant, discarded)).IsEqualTo(0);
    }

    private Task<long> SentAsync(TenantId tenant, Guid widget) =>
        app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM widgets.outbox_messages WHERE tenant_id = '{tenant}' AND payload::text LIKE '%{widget}%'"
        );
}
