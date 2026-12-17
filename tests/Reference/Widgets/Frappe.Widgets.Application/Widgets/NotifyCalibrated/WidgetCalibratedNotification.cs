using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Widgets.Application.Widgets.NotifyCalibrated;

/// <summary>Tells the contact of a widget that it is calibrated.</summary>
[InternalMessage("notification.widget_calibrated")]
internal sealed record WidgetCalibratedNotification(Guid WidgetId) : INotification;
