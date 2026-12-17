using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Contracts.Commands;
using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Domain.Widgets;
using Command = Frappe.Widgets.Application.Calibrations.RunCalibration.RunCalibration;

namespace Frappe.Widgets.Presentation.Calibrations.RunCalibration;

/// <summary>A command repeated after the attempt settled changes nothing, and neither does one that arrives after its cancellation.</summary>
[AlreadyHandled(CalibrationErrors.AlreadySettledCode)]
internal sealed class RunCalibrationSubscriber(ICommandHandler<Command, Result> handler) : ISubscriber<RunCalibrationV1>
{
    public ValueTask<Result> Handle(IncomingMessage<RunCalibrationV1> incoming, CancellationToken cancellationToken) =>
        handler.Handle(
            new(
                new CalibrationId(incoming.Payload.CalibrationId),
                new WidgetId(incoming.Payload.WidgetId),
                incoming.IsExpired
            ),
            cancellationToken
        );
}
