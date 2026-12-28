using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Support.MailBusinessSuspended;

/// <summary>Tells an owner that support stopped the business, and why.</summary>
/// <param name="PersonId">The owner who reads it.</param>
/// <param name="Reason">Why, out of a short list. What support wrote about the case is never in a mail.</param>
[InternalMessage("notification.business_suspended")]
internal sealed record BusinessSuspendedNotification(Guid PersonId, SuspensionReason Reason) : INotification;
