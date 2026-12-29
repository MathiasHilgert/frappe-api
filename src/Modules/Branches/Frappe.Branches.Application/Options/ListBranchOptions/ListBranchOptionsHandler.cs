using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Options.ListBranchOptions;

internal sealed class ListBranchOptionsHandler(BranchCatalogue catalogue)
    : IQueryHandler<ListBranchOptions, Result<BranchOptionsResponse>>
{
    public async ValueTask<Result<BranchOptionsResponse>> Handle(
        ListBranchOptions query,
        CancellationToken cancellationToken
    ) => await catalogue.ReadAsync(cancellationToken);
}
