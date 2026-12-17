using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Contracts.Commands;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Presentation.Widgets.ArchiveWidget;

/// <summary>
/// The one consumer of the archive command. Archiving twice is the same as archiving once, and the command may
/// arrive before the widget it names is visible.
/// </summary>
[AlreadyHandled(WidgetErrors.NotActiveCode)]
[RetryOn(WidgetErrors.NotFoundCode)]
internal sealed class ArchiveWidgetSubscriber(
    ICommandHandler<Application.Widgets.ArchiveWidget.ArchiveWidget, Result> handler
) : ISubscriber<ArchiveWidgetV1>
{
    public ValueTask<Result> Handle(IncomingMessage<ArchiveWidgetV1> incoming, CancellationToken cancellationToken) =>
        handler.Handle(new(new WidgetId(incoming.Payload.WidgetId)), cancellationToken);
}
