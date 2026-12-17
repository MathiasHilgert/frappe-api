using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Domain.Calibrations.Events;

namespace Frappe.Widgets.Application.Calibrations.RunCalibration;

internal sealed class CalibrationCompletedPublisher : IPublisher<CalibrationCompleted, CalibrationCompletedV1>
{
    public CalibrationCompletedV1 Map(CalibrationCompleted domainEvent) =>
        new(domainEvent.CalibrationId.Value, domainEvent.WidgetId.Value, domainEvent.CompletedAt);
}
