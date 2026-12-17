using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Domain.Calibrations.Events;

namespace Frappe.Widgets.Application.Calibrations.RevertCalibration;

internal sealed class CalibrationRevertedPublisher : IPublisher<CalibrationReverted, CalibrationRevertedV1>
{
    public CalibrationRevertedV1 Map(CalibrationReverted domainEvent) =>
        new(domainEvent.CalibrationId.Value, domainEvent.WidgetId.Value, domainEvent.RevertedAt);
}
