using Frappe.Identity.Domain.Subjects.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Identity.Application.Passwords.MailPasswordChanged;

internal sealed class PasswordChangedNotificationPublisher : IPublisher<PasswordChanged, PasswordChangedNotification>
{
    public PasswordChangedNotification Map(PasswordChanged domainEvent) => new(domainEvent.SubjectId.Value);
}
