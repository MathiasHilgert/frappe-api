using Frappe.Branches.Application.Holidays;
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
    PendingHolidays holidays,
    BranchPresenter presenter
) : IQueryHandler<GetBranch, Result<BranchResponse>>
{
    public async ValueTask<Result<BranchResponse>> Handle(GetBranch query, CancellationToken cancellationToken)
    {
        if (await branches.FindWholeAsync(query.BranchId, cancellationToken) is not { } whole)
            return BranchErrors.NotFound(query.BranchId);

        var (stored, profile) = whole;
        var business = await businesses.GetAsync(cancellationToken);
        if (business.IsFailure)
            return business.Error;

        var names = await places.NameAsync(
            [stored.Branch.Locality, .. stored.Schedule.Stops.Select(stop => stop.Locality)],
            cancellationToken
        );
        if (names.IsFailure)
            return names.Error;

        var pending = await holidays.OfAsync(stored, cancellationToken);
        if (pending.IsFailure)
            return pending.Error;

        return presenter.Present(
            whole,
            business.Value,
            names.Value,
            pending.Value,
            (stored.Branch.Version, profile.Version, stored.Schedule.Version)
        );
    }
}
