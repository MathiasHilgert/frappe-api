using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferDeclined;

/// <summary>Tells whoever offered the business that whoever they chose said no.</summary>
[InternalMessage("notification.ownership_transfer_declined")]
internal sealed record OwnershipTransferDeclinedNotification(Guid OfferedBy, Guid PersonId) : INotification;
