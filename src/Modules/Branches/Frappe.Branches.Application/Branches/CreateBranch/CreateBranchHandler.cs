using Frappe.Branches.Application.Branches.GetBranch;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Rosters;
using Frappe.Branches.Domain.Schedules;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.CreateBranch;

/// <summary>
/// What is asked to others comes first, and the roster is held after it: two people who create at the same time take turns for
/// as short as it can be, and never pass the maximum.
/// </summary>
internal sealed class CreateBranchHandler(
    IRosterRepository rosters,
    IBranchRepository branches,
    IScheduleRepository schedules,
    IBusinessesFacade businesses,
    IBranchOptions options,
    BranchPlaces places,
    BranchPresenter presenter,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<CreateBranch, Result<BranchResponse>>
{
    public async ValueTask<Result<BranchResponse>> Handle(CreateBranch command, CancellationToken cancellationToken)
    {
        var business = await businesses.GetAsync(cancellationToken);
        if (business.IsFailure)
            return business.Error;

        var type = await options.FindTypeAsync(command.Type, cancellationToken);
        var place = await places.ChooseAsync(command.Locality, cancellationToken);
        if (
            BranchErrors.Together(
                ("type", type is null or { IsRetired: true } ? BranchTypeCode.Unknown : null),
                ("locality", place.IsFailure ? place.Error : null)
            ) is
            { } wrong
        )
            return wrong;

        var limit = await rosters.HoldAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken);
        if (await rosters.CountAsync(cancellationToken) >= limit)
            return BranchErrors.LimitReached(limit);

        var now = time.GetUtcNow();
        var branch = Branch.Create(
            BranchId.New(),
            new(
                command.Name,
                command.Type,
                type!.Proposes,
                type.ShowsAddress,
                place.Value.Country,
                new(place.Value.Locality.Code),
                place.Value.Currency,
                Locale.Create(business.Value.Language).Value
            ),
            now
        );
        var schedule = Schedule.Of(branch.Id, place.Value.Zone, now);
        branches.Add(branch);
        schedules.Add(schedule);
        return presenter.Present(
            new(branch, schedule, type.HasStops),
            business.Value,
            place.Value.Locality,
            (BranchPresenter.FirstVersion, BranchPresenter.FirstVersion)
        );
    }
}
