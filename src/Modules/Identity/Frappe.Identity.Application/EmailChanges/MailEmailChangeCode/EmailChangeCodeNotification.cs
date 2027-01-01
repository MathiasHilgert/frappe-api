using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Identity.Application.EmailChanges.MailEmailChangeCode;

/// <summary>
/// Asks for the mail of a change of address. It carries no code and no address: whoever writes the mail works them out.
/// </summary>
[InternalMessage("notification.email_change_code", IsGlobal = true)]
internal sealed record EmailChangeCodeNotification(Guid EmailChangeId) : INotification;
