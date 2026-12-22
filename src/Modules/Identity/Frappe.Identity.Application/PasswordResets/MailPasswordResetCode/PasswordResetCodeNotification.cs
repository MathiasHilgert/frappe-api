using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Identity.Application.PasswordResets.MailPasswordResetCode;

/// <summary>
/// Asks for the mail of a password reset. It carries no code and no address: whoever writes the mail works them out.
/// </summary>
[InternalMessage("notification.password_reset_code", IsGlobal = true)]
internal sealed record PasswordResetCodeNotification(Guid PasswordResetId) : INotification;
