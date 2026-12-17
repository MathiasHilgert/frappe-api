using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Contracts.Commands;
using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Domain.Widgets;
using Command = Frappe.Widgets.Application.Calibrations.CancelCalibration.CancelCalibration;

namespace Frappe.Widgets.Presentation.Calibrations.CancelCalibration;

/// <summary>Cancelling what already ended changes nothing.</summary>
[AlreadyHandled(CalibrationErrors.AlreadySettledCode)]
internal sealed class CancelCalibrationSubscriber(ICommandHandler<Command, Result> handler)
    : ISubscriber<CancelCalibrationV1>
{
    public ValueTask<Result> Handle(
        IncomingMessage<CancelCalibrationV1> incoming,
        CancellationToken cancellationToken
    ) =>
        handler.Handle(
            new(new CalibrationId(incoming.Payload.CalibrationId), new WidgetId(incoming.Payload.WidgetId)),
            cancellationToken
        );
}
