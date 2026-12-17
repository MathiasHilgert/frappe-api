using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Domain.Ledger;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Presentation.Ledger.RecordLedgerEntry;

/// <summary>A module may consume its own events for follow-up work after commit.</summary>
internal sealed class WidgetAssembledSubscriber(
    ICommandHandler<Application.Ledger.RecordLedgerEntry.RecordLedgerEntry, Result> handler
) : ISubscriber<WidgetAssembledV1>
{
    public ValueTask<Result> Handle(IncomingMessage<WidgetAssembledV1> incoming, CancellationToken cancellationToken) =>
        handler.Handle(new(new WidgetId(incoming.Payload.WidgetId), LedgerKind.Assembled), cancellationToken);
}
