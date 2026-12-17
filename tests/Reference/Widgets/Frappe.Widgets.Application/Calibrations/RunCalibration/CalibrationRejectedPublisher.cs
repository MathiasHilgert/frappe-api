using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Domain.Calibrations.Events;

namespace Frappe.Widgets.Application.Calibrations.RunCalibration;

internal sealed class CalibrationRejectedPublisher : IPublisher<CalibrationRejected, CalibrationRejectedV1>
{
    public CalibrationRejectedV1 Map(CalibrationRejected domainEvent) =>
        new(domainEvent.CalibrationId.Value, domainEvent.WidgetId.Value, domainEvent.RejectedAt);
}
