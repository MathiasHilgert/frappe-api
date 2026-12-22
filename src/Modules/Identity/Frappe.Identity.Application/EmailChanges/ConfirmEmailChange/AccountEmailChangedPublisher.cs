using Frappe.Identity.Contracts.Events;
using Frappe.Identity.Domain.Subjects.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Identity.Application.EmailChanges.ConfirmEmailChange;

internal sealed class AccountEmailChangedPublisher : IPublisher<AccountMoved, AccountEmailChangedV1>
{
    public AccountEmailChangedV1 Map(AccountMoved domainEvent) => new(domainEvent.SubjectId.Value, domainEvent.At);
}
