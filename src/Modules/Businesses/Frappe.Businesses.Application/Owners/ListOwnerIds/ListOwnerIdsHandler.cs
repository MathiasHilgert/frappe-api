using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Owners.ListOwnerIds;

internal sealed class ListOwnerIdsHandler(IListOwnerIdsQueryService owners, ICurrentPrincipal caller)
    : IQueryHandler<ListOwnerIds, Result<OwnerIds>>
{
    public async ValueTask<Result<OwnerIds>> Handle(ListOwnerIds query, CancellationToken cancellationToken) =>
        new OwnerIds(await owners.ListAsync(caller.Business(), cancellationToken));
}
