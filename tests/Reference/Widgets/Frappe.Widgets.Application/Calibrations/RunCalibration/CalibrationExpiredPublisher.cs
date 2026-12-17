using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Domain.Calibrations.Events;

namespace Frappe.Widgets.Application.Calibrations.RunCalibration;

internal sealed class CalibrationExpiredPublisher : IPublisher<CalibrationExpired, CalibrationExpiredV1>
{
    public CalibrationExpiredV1 Map(CalibrationExpired domainEvent) =>
        new(domainEvent.CalibrationId.Value, domainEvent.WidgetId.Value, domainEvent.ExpiredAt);
}
