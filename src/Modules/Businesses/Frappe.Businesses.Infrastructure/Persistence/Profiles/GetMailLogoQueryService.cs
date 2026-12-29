using Frappe.Businesses.Application.Logos.GetMailLogo;
using Frappe.Businesses.Domain.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Profiles;

internal sealed class GetMailLogoQueryService(BusinessesDbContext context) : IGetMailLogoQueryService
{
    public Task<byte[]?> FindAsync(BusinessId id, CancellationToken cancellationToken) =>
        context
            .MailLogos.AsNoTracking()
            .Where(logo => logo.BusinessId == id)
            .Select(logo => logo.Png)
            .SingleOrDefaultAsync(cancellationToken);
}
