using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Ports;

internal interface IBusinessRepository
{
    void Add(Business business);

    /// <summary>Writes down that it passed to another primary owner.</summary>
    void Keep(OwnershipTransfer transfer);

    /// <summary>
    /// Holds the business until the work ends, and then reads it with its owners and invitations: whoever changes who
    /// commands takes turns, and the second one sees what the first one did.
    /// </summary>
    Task<Business?> HoldAsync(BusinessId id, CancellationToken cancellationToken);
}
