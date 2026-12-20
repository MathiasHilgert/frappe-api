using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Localities.GetLocality;

internal sealed class GetLocalityHandler(IGetLocalityQueryService localities)
    : IQueryHandler<GetLocality, Result<LocalityDetails>>
{
    public async ValueTask<Result<LocalityDetails>> Handle(GetLocality query, CancellationToken cancellationToken)
    {
        var locality = await localities.GetAsync(query.Country, query.Code, cancellationToken);
        return locality is null ? LocalityErrors.NotFound(query.Code) : locality;
    }
}
