using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Domain.Ledger;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Presentation.Ledger.RecordLedgerEntry;

/// <summary>Status events are snapshots, so an older one arriving late is dropped before the handler runs.</summary>
[LatestStateOnly]
internal sealed class WidgetStatusChangedSubscriber(
    ICommandHandler<Application.Ledger.RecordLedgerEntry.RecordLedgerEntry, Result> handler
) : ISubscriber<WidgetStatusChangedV1>
{
    public async ValueTask<Result> Handle(
        IncomingMessage<WidgetStatusChangedV1> incoming,
        CancellationToken cancellationToken
    )
    {
        var kind = LedgerKind.OfStatus(incoming.Payload.Status);
        return kind.IsFailure
            ? kind.Error
            : await handler.Handle(new(new WidgetId(incoming.Payload.WidgetId), kind.Value), cancellationToken);
    }
}
