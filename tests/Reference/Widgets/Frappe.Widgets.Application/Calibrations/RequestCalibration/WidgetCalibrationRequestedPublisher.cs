using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Application.Calibrations.CalibrateWidget;
using Frappe.Widgets.Domain.Widgets.Events;

namespace Frappe.Widgets.Application.Calibrations.RequestCalibration;

/// <summary>A domain event never starts a saga: it becomes a module-private message, and that does.</summary>
internal sealed class WidgetCalibrationRequestedPublisher : IPublisher<WidgetCalibrationRequested, CalibrationRequested>
{
    public CalibrationRequested Map(WidgetCalibrationRequested domainEvent) =>
        new(domainEvent.CalibrationId.Value, domainEvent.WidgetId.Value);
}
