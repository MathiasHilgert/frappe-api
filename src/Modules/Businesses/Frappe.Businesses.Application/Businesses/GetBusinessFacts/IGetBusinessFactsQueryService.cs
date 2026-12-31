using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Businesses.GetBusinessFacts;

internal interface IGetBusinessFactsQueryService
{
    /// <summary>The business; none when nobody enters it any more.</summary>
    Task<StoredFacts?> FindAsync(BusinessId id, CancellationToken cancellationToken);
}
