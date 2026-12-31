using Frappe.Geo.Contracts;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Localities.ListLocalityNames;

internal sealed class ListLocalityNamesHandler(IListLocalityNamesQueryService localities)
    : IQueryHandler<ListLocalityNames, Result<LocalityNames>>
{
    public async ValueTask<Result<LocalityNames>> Handle(ListLocalityNames query, CancellationToken cancellationToken)
    {
        if (query.Codes.Count > IGeoFacade.MaxLocalities)
            return LocalityErrors.TooMany(IGeoFacade.MaxLocalities);

        return query.Codes.Count == 0
            ? new LocalityNames([])
            : new LocalityNames(await localities.ListAsync(query.Codes, cancellationToken));
    }
}
