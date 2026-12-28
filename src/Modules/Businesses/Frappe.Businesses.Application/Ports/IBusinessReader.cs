using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Ports;

/// <summary>Reads the business of the work, whole.</summary>
internal interface IBusinessReader
{
    /// <summary>The business, or <see langword="null"/> when that person does not own it or nobody enters it any more.</summary>
    Task<StoredBusiness?> FindAsync(BusinessId id, PersonId owner, CancellationToken cancellationToken);
}
