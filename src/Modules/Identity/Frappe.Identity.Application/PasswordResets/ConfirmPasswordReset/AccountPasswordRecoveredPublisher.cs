using Frappe.Identity.Contracts.Events;
using Frappe.Identity.Domain.Subjects.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;

internal sealed class AccountPasswordRecoveredPublisher : IPublisher<PasswordRecovered, AccountPasswordChangedV1>
{
    public AccountPasswordChangedV1 Map(PasswordRecovered domainEvent) =>
        new(domainEvent.SubjectId.Value, domainEvent.At);
}
