using Frappe.Geo.Application.Languages.ListLanguages;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Languages;

internal sealed class ListLanguagesQueryService(GeoDbContext context) : IListLanguagesQueryService
{
    public async Task<IReadOnlyList<LanguageName>> ListAsync(CancellationToken cancellationToken) =>
        await context
            .Languages.AsNoTracking()
            .Where(language => !language.IsRetired)
            .Select(language => new LanguageName(
                language.Id.Value,
                language.Name,
                language.OwnName,
                language.Direction
            ))
            .ToListAsync(cancellationToken);
}
