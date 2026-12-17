using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Domain.Calibrations.Events;

namespace Frappe.Widgets.Application.Calibrations.RevertCalibration;

internal sealed class CalibrationRevertRequestedPublisher : IPublisher<CalibrationRevertRequested, CalibrationRevertDue>
{
    public CalibrationRevertDue Map(CalibrationRevertRequested domainEvent) => new(domainEvent.CalibrationId.Value);
}
