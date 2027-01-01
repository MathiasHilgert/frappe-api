using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Support.ShowBranch;

internal sealed class ShowBranchHandler(
    IBranchReader branches,
    IBusinessesFacade businesses,
    PendingHolidays holidays,
    ICurrentLocale current,
    TimeProvider time,
    IAuditNote audit
) : IQueryHandler<ShowBranch, Result<BranchFile>>
{
    public async ValueTask<Result<BranchFile>> Handle(ShowBranch query, CancellationToken cancellationToken)
    {
        if (await branches.FindWholeAsync(query.BranchId, cancellationToken) is not { } whole)
            return BranchErrors.NotFound(query.BranchId);

        var (stored, profile) = whole;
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
        var facts = stored.Schedule.FactsAt(now);
        var timetable = stored.Schedule.AsTimetable(stored.HasStops);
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
            BranchPresenter.IsReached(profile, business.Value),
            BranchPresenter.MissingOf(whole, business.Value, now),
            branch.Currency.Value,
            profile.Language.Value,
            [.. profile.Tags.Select(tag => tag.Value)],
            ShownDescription.Of(profile.Description, business.Value.Description, current),
            branch.LaunchedAt,
            branch.LastDay,
            branch.ClosedForGoodAt,
            branch.ClosingReason?.Value,
            opening,
            pending.Value,
            PublishedSchedule.Of(facts),
            [.. facts.Dates.Select(ShownDate.Of)],
            [.. facts.Periods.Select(ShownPeriod.Of)],
            [.. facts.InForce.Select(change => LiveChangeResponse.Of(change, timetable))],
            room.Limit,
            room.Counted
        );
    }
}
