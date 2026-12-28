using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Types;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Types;

internal sealed class BusinessTypes(BusinessesDbContext context) : IBusinessTypes
{
    public async Task<IReadOnlyList<BusinessType>> ListOfferedAsync(CancellationToken cancellationToken) =>
        await context
            .Types.AsNoTracking()
            .Where(type => !type.IsRetired)
            .OrderBy(type => type.Position)
            .ToListAsync(cancellationToken);
}
