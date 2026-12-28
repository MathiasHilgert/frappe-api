using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Businesses.ListBusinesses;

internal interface IListBusinessesQueryService
{
    /// <summary>
    /// At most <paramref name="take"/> businesses of that person by name, after the one of the last page, without those
    /// that nobody enters any more. There is none after a business that is not theirs.
    /// </summary>
    Task<IReadOnlyList<OwnedBusiness>> ListAsync(
        PersonId owner,
        BusinessId? after,
        int take,
        CancellationToken cancellationToken
    );
}
