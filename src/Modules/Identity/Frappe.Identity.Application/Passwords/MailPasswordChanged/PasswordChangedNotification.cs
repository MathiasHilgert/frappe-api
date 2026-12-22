using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Identity.Application.Passwords.MailPasswordChanged;

/// <summary>Tells somebody that their password changed.</summary>
[InternalMessage("notification.password_changed", IsGlobal = true)]
internal sealed record PasswordChangedNotification(Guid SubjectId) : INotification;
