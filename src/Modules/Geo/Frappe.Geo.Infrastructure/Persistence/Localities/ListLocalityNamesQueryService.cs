using Frappe.Geo.Application.Localities;
using Frappe.Geo.Application.Localities.ListLocalityNames;
using Frappe.Geo.Domain.Localities;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Localities;

internal sealed class ListLocalityNamesQueryService(GeoDbContext context) : IListLocalityNamesQueryService
{
    public async Task<IReadOnlyList<LocalityReference>> ListAsync(
        IReadOnlyList<LocalityCode> codes,
        CancellationToken cancellationToken
    ) =>
        await context
            .Localities.AsNoTracking()
            .Where(locality => codes.Contains(locality.Id))
            .Select(locality => new LocalityReference(locality.Id.Value, locality.Name))
            .ToListAsync(cancellationToken);
}
