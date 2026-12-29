using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Support.ShowBranch;

internal sealed class ShowBranchHandler(
    IBranchReader branches,
    IBusinessesFacade businesses,
    PendingHolidays holidays,
    TimeProvider time,
    IAuditNote audit
) : IQueryHandler<ShowBranch, Result<BranchFile>>
{
    public async ValueTask<Result<BranchFile>> Handle(ShowBranch query, CancellationToken cancellationToken)
    {
        if (await branches.FindAsync(query.BranchId, cancellationToken) is not { } stored)
            return BranchErrors.NotFound(query.BranchId);

        audit.About<Branch>(query.BranchId.Value.ToString("D"));
        var business = await businesses.GetAsync(cancellationToken);
        if (business.IsFailure)
            return business.Error;

        var pending = await holidays.OfAsync(stored, cancellationToken);
        if (pending.IsFailure)
            return pending.Error;

        var room = await branches.RoomAsync(cancellationToken);
        var now = time.GetUtcNow();
        var branch = stored.Branch;
        var opening = ShownOpening.At(stored, business.Value.IsActive, now, pending.Value);
        return new BranchFile(
            branch.Id.Value,
            branch.Name.Value,
            branch.Life.StateOn(opening.BusinessDay),
            business.Value.IsActive,
            branch.Type.Value,
            branch.Offers,
            branch.Country.Value,
            branch.Locality.Value,
            branch.Neighbourhood?.Value,
            branch.Address is not null,
            branch.IsAddressPublic,
            BranchPresenter.IsReached(branch, business.Value),
            BranchPresenter.MissingOf(stored, business.Value, now),
            branch.Currency.Value,
            branch.Language.Value,
            [.. branch.Tags.Select(tag => tag.Value)],
            branch.LaunchedAt,
            branch.LastDay,
            branch.ClosedForGoodAt,
            branch.ClosingReason?.Value,
            opening,
            PublishedSchedule.Of(stored.Schedule.FactsAt(now)),
            room.Limit,
            room.Counted
        );
    }
}
