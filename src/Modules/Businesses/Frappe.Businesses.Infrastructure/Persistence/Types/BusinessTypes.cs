using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;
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

    public async Task<IReadOnlyList<LocalizedText>> NamesOfAsync(
        IReadOnlyList<BusinessTypeCode> codes,
        CancellationToken cancellationToken
    )
    {
        var names = await context
            .Types.AsNoTracking()
            .Where(type => codes.Contains(type.Id))
            .Select(type => new { type.Id, type.Name })
            .ToDictionaryAsync(type => type.Id, type => type.Name, cancellationToken);
        return [.. codes.Select(code => names[code])];
    }
}
