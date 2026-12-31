using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Openings;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.GetOpening;

internal sealed class GetOpeningHandler(
    IBranchReader branches,
    IBusinessesFacade businesses,
    PendingHolidays holidays,
    TimeProvider time
) : IQueryHandler<GetOpening, Result<OpeningResponse>>
{
    public async ValueTask<Result<OpeningResponse>> Handle(GetOpening query, CancellationToken cancellationToken)
    {
        if (await branches.FindAsync(query.BranchId, cancellationToken) is not { } stored)
            return BranchErrors.NotFound(query.BranchId);

        var business = await businesses.GetAsync(cancellationToken);
        if (business.IsFailure)
            return business.Error;

        var timetable = stored.Schedule.AsTimetable(stored.HasStops);
        var now = time.GetUtcNow();
        if (query.At is { } far && !OpeningReach.Has(timetable.ThereAt(now).DateTime, far))
            return BranchErrors.Together(("at", OpeningReach.TooFar))!;

        var instant = query.At is { } clock ? timetable.InstantOf(clock) : now;
        var pending = await holidays.OfAsync(stored, cancellationToken);
        if (pending.IsFailure)
            return pending.Error;

        return new OpeningResponse(
            timetable.ThereAt(instant),
            ShownOpening.At(stored, business.Value.IsActive, instant, pending.Value)
        );
    }
}
