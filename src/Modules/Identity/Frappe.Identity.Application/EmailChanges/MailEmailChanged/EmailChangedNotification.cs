using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Identity.Application.EmailChanges.MailEmailChanged;

/// <summary>Tells the address an account had that it has another. It carries neither.</summary>
[InternalMessage("notification.email_changed", IsGlobal = true)]
internal sealed record EmailChangedNotification(Guid EmailChangeId) : INotification;
