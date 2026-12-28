using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Closing.MailClosingSoon;

/// <summary>Tells an owner that the days to open the business again are ending.</summary>
/// <param name="PersonId">The owner who reads it.</param>
[InternalMessage("notification.closing_soon")]
internal sealed record ClosingSoonNotification(Guid PersonId) : INotification;
