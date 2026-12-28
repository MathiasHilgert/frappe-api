using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Support.ShowBusiness;

internal interface IShowBusinessQueryService
{
    Task<BusinessFile?> FindAsync(BusinessId id, DateTimeOffset now, CancellationToken cancellationToken);
}
