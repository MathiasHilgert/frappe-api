using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Owners.ListOwners;

internal interface IListOwnersQueryService
{
    Task<IReadOnlyList<StoredOwner>> ListAsync(BusinessId id, CancellationToken cancellationToken);
}
