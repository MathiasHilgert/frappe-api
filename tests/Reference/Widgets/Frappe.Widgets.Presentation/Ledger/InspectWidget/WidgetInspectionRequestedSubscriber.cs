using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ledger.InspectWidget;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Presentation.Ledger.InspectWidget;

internal sealed class WidgetInspectionRequestedSubscriber(
    ICommandHandler<Application.Ledger.InspectWidget.InspectWidget, Result> handler
) : ISubscriber<WidgetInspectionRequested>
{
    public ValueTask<Result> Handle(
        IncomingMessage<WidgetInspectionRequested> incoming,
        CancellationToken cancellationToken
    ) => handler.Handle(new(new WidgetId(incoming.Payload.WidgetId)), cancellationToken);
}
