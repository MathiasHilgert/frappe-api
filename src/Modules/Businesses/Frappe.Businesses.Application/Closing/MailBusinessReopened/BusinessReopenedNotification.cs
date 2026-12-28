using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Closing.MailBusinessReopened;

/// <summary>Tells an owner that the business is open again.</summary>
/// <param name="PersonId">The owner who reads it.</param>
/// <param name="ReopenedBy">Who opened it, who may not be the primary owner any more when they read it; none for support.</param>
[InternalMessage("notification.business_reopened")]
internal sealed record BusinessReopenedNotification(Guid PersonId, Guid? ReopenedBy) : INotification;
