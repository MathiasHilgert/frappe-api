using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Closing.MailBusinessReopened;

/// <summary>Tells an owner that the business is open again.</summary>
/// <param name="PersonId">The owner who reads it.</param>
[InternalMessage("notification.business_reopened")]
internal sealed record BusinessReopenedNotification(Guid PersonId) : INotification;
