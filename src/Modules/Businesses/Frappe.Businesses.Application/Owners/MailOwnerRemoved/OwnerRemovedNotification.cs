using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Owners.MailOwnerRemoved;

/// <summary>Tells somebody that they are not an owner any more, and who decided it.</summary>
[InternalMessage("notification.owner_removed")]
internal sealed record OwnerRemovedNotification(Guid PersonId, Guid RemovedBy) : INotification;
