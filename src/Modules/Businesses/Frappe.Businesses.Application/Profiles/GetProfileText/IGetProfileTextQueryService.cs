using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;

namespace Frappe.Businesses.Application.Profiles.GetProfileText;

internal interface IGetProfileTextQueryService
{
    Task<StoredText?> FindAsync(BusinessId business, ProfileText text, CancellationToken cancellationToken);
}
