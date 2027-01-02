using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Localities.GetSite;

internal sealed class GetSiteHandler(IGetSiteQueryService sites) : IQueryHandler<GetSite, Result<Site>>
{
    public async ValueTask<Result<Site>> Handle(GetSite query, CancellationToken cancellationToken) =>
        await sites.FindAsync(query.Locality, cancellationToken) is { } site
            ? site
            : LocalityErrors.NotFound(query.Locality);
}
