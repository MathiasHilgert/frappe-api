using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Owners.ListOwnerIds;

internal interface IListOwnerIdsQueryService
{
    /// <summary>The primary one first.</summary>
    Task<IReadOnlyList<PersonId>> ListAsync(BusinessId id, CancellationToken cancellationToken);
}
