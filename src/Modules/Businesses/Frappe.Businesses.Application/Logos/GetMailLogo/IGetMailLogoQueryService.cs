using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Logos.GetMailLogo;

internal interface IGetMailLogoQueryService
{
    Task<byte[]?> FindAsync(BusinessId id, CancellationToken cancellationToken);
}
