using Frappe.Branches.Application.Ports;
using Frappe.Branches.Contracts;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Openings;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.GetOpeningFacts;

internal sealed class GetOpeningFactsHandler(IBranchReader branches, IBusinessesFacade businesses, TimeProvider time)
    : IQueryHandler<GetOpeningFacts, Result<OpeningFacts>>
{
    public async ValueTask<Result<OpeningFacts>> Handle(GetOpeningFacts query, CancellationToken cancellationToken)
    {
        // Before anything is worked out: the calendar ends, and an instant may be near one of its ends.
        if (!OpeningReach.Has(time.GetUtcNow().UtcDateTime, query.At.UtcDateTime))
            return OpeningReach.TooFar;

        if (await branches.FindAsync(query.BranchId, cancellationToken) is not { } stored)
            return BranchErrors.NotFound(query.BranchId);

        var business = await businesses.GetAsync(cancellationToken);
        if (business.IsFailure)
            return business.Error;

        var (branch, schedule, hasStops) = stored;
        var opening = Opening
            .At(
                business.Value.IsActive,
                branch.Life,
                branch.Offers.ToHashSet(),
                schedule.AsTimetable(hasStops),
                query.At
            )
            .Services[query.Service];
        return PublishedOpening.Of(opening);
    }
}
