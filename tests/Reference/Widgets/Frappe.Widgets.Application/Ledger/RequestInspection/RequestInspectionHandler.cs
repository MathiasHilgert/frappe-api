using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ledger.InspectWidget;
using Frappe.Widgets.Contracts.Commands;

namespace Frappe.Widgets.Application.Ledger.RequestInspection;

/// <summary>Work that follows a write is always a message through the outbox, never a call made after commit.</summary>
internal sealed class RequestInspectionHandler(IMessageSender messages) : ICommandHandler<RequestInspection, Result>
{
    public ValueTask<Result> Handle(RequestInspection command, CancellationToken cancellationToken)
    {
        messages.Send(new WidgetInspectionRequested(command.WidgetId.Value));
        if (command.ThenArchive)
            messages.Send(new ArchiveWidgetV1(command.WidgetId.Value));

        return ValueTask.FromResult(Result.Success);
    }
}
