using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Types.ListBusinessTypes;

internal sealed class ListBusinessTypesHandler(BusinessTypeCatalogue catalogue)
    : IQueryHandler<ListBusinessTypes, Result<OffsetPage<BusinessTypeSummary>>>
{
    public async ValueTask<Result<OffsetPage<BusinessTypeSummary>>> Handle(
        ListBusinessTypes query,
        CancellationToken cancellationToken
    )
    {
        var offered = await catalogue.OfferedAsync(cancellationToken);
        return OffsetPage.From([.. offered.Skip(query.Page.Skip).Take(query.Page.PageSize)], query.Page, offered.Count);
    }
}
