using Frappe.Identity.Domain.PasswordResets.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Identity.Application.PasswordResets.MailPasswordResetCode;

internal sealed class PasswordResetCodeNotificationPublisher
    : IPublisher<PasswordResetCodeDue, PasswordResetCodeNotification>
{
    public PasswordResetCodeNotification Map(PasswordResetCodeDue domainEvent) =>
        new(domainEvent.PasswordResetId.Value);
}
