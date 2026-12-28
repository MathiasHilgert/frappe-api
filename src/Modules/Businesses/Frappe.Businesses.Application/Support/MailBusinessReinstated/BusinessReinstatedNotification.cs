using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Support.MailBusinessReinstated;

/// <summary>Tells an owner that the business is not suspended any more.</summary>
/// <param name="PersonId">The owner who reads it.</param>
[InternalMessage("notification.business_reinstated")]
internal sealed record BusinessReinstatedNotification(Guid PersonId) : INotification;
