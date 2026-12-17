using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Domain.Widgets.Events;

namespace Frappe.Widgets.Application.Widgets.NotifyCalibrated;

internal sealed class WidgetCalibratedNotificationPublisher : IPublisher<WidgetCalibrated, WidgetCalibratedNotification>
{
    public WidgetCalibratedNotification Map(WidgetCalibrated domainEvent) => new(domainEvent.WidgetId.Value);
}
