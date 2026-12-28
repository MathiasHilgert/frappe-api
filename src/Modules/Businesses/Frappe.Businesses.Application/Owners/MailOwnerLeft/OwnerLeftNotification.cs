using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Owners.MailOwnerLeft;

/// <summary>Tells the primary owner that another one left.</summary>
[InternalMessage("notification.owner_left")]
internal sealed record OwnerLeftNotification(Guid PersonId) : INotification;
