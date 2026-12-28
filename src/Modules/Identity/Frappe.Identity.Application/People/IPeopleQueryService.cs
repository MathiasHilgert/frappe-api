using Frappe.Identity.Contracts;
using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.People;

internal interface IPeopleQueryService
{
    Task<IReadOnlyList<IdentityPerson>> ListAsync(IReadOnlyList<SubjectId> people, CancellationToken cancellationToken);

    Task<bool> HasAccountAsync(Email email, CancellationToken cancellationToken);

    Task<IReadOnlyList<AccountTakeover>> ListTakeoversAsync(SubjectId person, CancellationToken cancellationToken);
}
