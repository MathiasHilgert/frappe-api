using Frappe.Identity.Contracts.Events;
using Frappe.Identity.Domain.Subjects.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Identity.Application.Registrations.ConfirmRegistration;

internal sealed class AccountRegisteredPublisher : IPublisher<AccountRegistered, AccountRegisteredV1>
{
    public AccountRegisteredV1 Map(AccountRegistered domainEvent) => new(domainEvent.SubjectId.Value, domainEvent.At);
}
