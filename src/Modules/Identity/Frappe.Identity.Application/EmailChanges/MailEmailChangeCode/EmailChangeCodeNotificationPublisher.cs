using Frappe.Identity.Domain.EmailChanges.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Identity.Application.EmailChanges.MailEmailChangeCode;

internal sealed class EmailChangeCodeNotificationPublisher : IPublisher<EmailChangeCodeDue, EmailChangeCodeNotification>
{
    public EmailChangeCodeNotification Map(EmailChangeCodeDue domainEvent) => new(domainEvent.EmailChangeId.Value);
}
