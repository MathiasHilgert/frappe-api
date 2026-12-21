using Frappe.Identity.Domain.EmailChanges.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Identity.Application.EmailChanges.MailEmailChanged;

internal sealed class EmailChangedNotificationPublisher : IPublisher<EmailChanged, EmailChangedNotification>
{
    public EmailChangedNotification Map(EmailChanged domainEvent) => new(domainEvent.EmailChangeId.Value);
}
