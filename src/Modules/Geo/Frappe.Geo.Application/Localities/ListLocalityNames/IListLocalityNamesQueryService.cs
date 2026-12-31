using Frappe.Geo.Domain.Localities;

namespace Frappe.Geo.Application.Localities.ListLocalityNames;

internal interface IListLocalityNamesQueryService
{
    Task<IReadOnlyList<LocalityReference>> ListAsync(
        IReadOnlyList<LocalityCode> codes,
        CancellationToken cancellationToken
    );
}
