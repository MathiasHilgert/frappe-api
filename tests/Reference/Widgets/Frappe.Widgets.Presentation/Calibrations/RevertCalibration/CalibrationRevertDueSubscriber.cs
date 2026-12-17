using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Calibrations.RevertCalibration;
using Frappe.Widgets.Domain.Calibrations;
using Command = Frappe.Widgets.Application.Calibrations.RevertCalibration.RevertCalibration;

namespace Frappe.Widgets.Presentation.Calibrations.RevertCalibration;

/// <summary>Two requests to revert one calibration revert it once.</summary>
[AlreadyHandled(CalibrationErrors.AlreadySettledCode)]
internal sealed class CalibrationRevertDueSubscriber(ICommandHandler<Command, Result> handler)
    : ISubscriber<CalibrationRevertDue>
{
    public ValueTask<Result> Handle(
        IncomingMessage<CalibrationRevertDue> incoming,
        CancellationToken cancellationToken
    ) => handler.Handle(new(new CalibrationId(incoming.Payload.CalibrationId)), cancellationToken);
}
