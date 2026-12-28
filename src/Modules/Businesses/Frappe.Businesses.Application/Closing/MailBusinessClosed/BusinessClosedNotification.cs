using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Closing.MailBusinessClosed;

/// <summary>Tells an owner that the business was closed.</summary>
/// <param name="PersonId">The owner who reads it.</param>
[InternalMessage("notification.business_closed")]
internal sealed record BusinessClosedNotification(Guid PersonId) : INotification;
