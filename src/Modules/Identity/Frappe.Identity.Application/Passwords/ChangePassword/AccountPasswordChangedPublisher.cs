using Frappe.Identity.Contracts.Events;
using Frappe.Identity.Domain.Subjects.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Identity.Application.Passwords.ChangePassword;

internal sealed class AccountPasswordChangedPublisher : IPublisher<PasswordChanged, AccountPasswordChangedV1>
{
    public AccountPasswordChangedV1 Map(PasswordChanged domainEvent) =>
        new(domainEvent.SubjectId.Value, domainEvent.At);
}
