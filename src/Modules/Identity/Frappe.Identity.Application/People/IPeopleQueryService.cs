using Frappe.Identity.Application.Registrations.RegisterInvited;
using Frappe.Identity.Contracts;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Domain;

namespace Frappe.Identity.Application.People;

internal interface IPeopleQueryService
{
    Task<IReadOnlyList<IdentityPerson>> ListAsync(IReadOnlyList<SubjectId> people, CancellationToken cancellationToken);

    /// <summary>The language of the account of an address; <see langword="null"/> when it has none.</summary>
    Task<Locale?> FindLanguageAsync(Email email, CancellationToken cancellationToken);

    Task<AddressUse> FindUseAsync(ProvenEmail proven, CancellationToken cancellationToken);

    Task<IReadOnlyList<AccountTakeover>> ListTakeoversAsync(SubjectId person, CancellationToken cancellationToken);
}
