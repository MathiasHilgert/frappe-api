using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Ports;

internal interface IBusinessRepository
{
    void Add(Business business);

    /// <summary>Writes down that it passed to another primary owner.</summary>
    void Keep(OwnershipTransfer transfer);

    /// <summary>
    /// The last transfer of the business that person offered between two moments, whenever it was accepted, unless it was
    /// undone or the business came back to them since.
    /// </summary>
    Task<OwnershipTransfer?> FindTransferAsync(
        BusinessId id,
        PersonId from,
        DateTimeOffset since,
        DateTimeOffset until,
        CancellationToken cancellationToken
    );

    /// <summary>The businesses that person is the primary owner of, always in the same order.</summary>
    Task<IReadOnlyList<BusinessId>> ListOfAsync(PersonId primaryOwner, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes what is kept next to a business that is erased, out of the reach of the platform because no tenant guards it:
    /// its card, who handed it over and which request created it.
    /// </summary>
    Task ForgetAsync(BusinessId id, CancellationToken cancellationToken);

    /// <summary>
    /// Holds the business until the work ends, and then reads it with its owners and invitations: whoever changes who
    /// commands takes turns, and the second one sees what the first one did.
    /// </summary>
    Task<Business?> HoldAsync(BusinessId id, CancellationToken cancellationToken);
}
