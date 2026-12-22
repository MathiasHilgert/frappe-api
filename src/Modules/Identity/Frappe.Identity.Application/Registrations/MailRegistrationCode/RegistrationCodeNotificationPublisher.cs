using Frappe.Identity.Domain.Registrations.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Identity.Application.Registrations.MailRegistrationCode;

internal sealed class RegistrationCodeNotificationPublisher
    : IPublisher<RegistrationCodeDue, RegistrationCodeNotification>
{
    public RegistrationCodeNotification Map(RegistrationCodeDue domainEvent) => new(domainEvent.RegistrationId.Value);
}
