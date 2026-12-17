using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Domain.Calibrations.Events;

namespace Frappe.Widgets.Application.Calibrations.CancelCalibration;

internal sealed class CalibrationCancelledPublisher : IPublisher<CalibrationCancelled, CalibrationCancelledV1>
{
    public CalibrationCancelledV1 Map(CalibrationCancelled domainEvent) =>
        new(domainEvent.CalibrationId.Value, domainEvent.WidgetId.Value, domainEvent.CancelledAt);
}
