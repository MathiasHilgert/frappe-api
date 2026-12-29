using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.GetBranch;

internal sealed class GetBranchHandler(
    IBranchReader branches,
    IBusinessesFacade businesses,
    BranchPlaces places,
    BranchPresenter presenter
) : IQueryHandler<GetBranch, Result<BranchResponse>>
{
    public async ValueTask<Result<BranchResponse>> Handle(GetBranch query, CancellationToken cancellationToken)
    {
        if (await branches.FindAsync(query.BranchId, cancellationToken) is not { } stored)
            return BranchErrors.NotFound(query.BranchId);

        var business = await businesses.GetAsync(cancellationToken);
        if (business.IsFailure)
            return business.Error;

        var names = await places.NameAsync([stored.Branch], cancellationToken);
        if (names.IsFailure)
            return names.Error;

        var locality = stored.Branch.Locality.Value;
        return presenter.Present(
            stored,
            business.Value,
            new(locality, names.Value[locality]),
            (stored.Branch.Version, stored.Schedule.Version)
        );
    }
}
