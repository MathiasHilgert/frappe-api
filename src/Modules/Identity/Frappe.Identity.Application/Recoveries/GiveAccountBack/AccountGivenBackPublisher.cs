using Frappe.Identity.Contracts.Events;
using Frappe.Identity.Domain.Subjects.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Identity.Application.Recoveries.GiveAccountBack;

internal sealed class AccountGivenBackPublisher : IPublisher<AccountGivenBack, AccountGivenBackV1>
{
    public AccountGivenBackV1 Map(AccountGivenBack domainEvent) =>
        new(domainEvent.SubjectId.Value, domainEvent.TakenAt, domainEvent.At);
}
