using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.SetAddress;

internal sealed class SetAddressHandler(
    IBranchRepository branches,
    IScheduleRepository schedules,
    IBranchOptions options,
    BranchPlaces places,
    BranchDays days,
    AnswersInForce answers,
    TimeProvider time
) : ICommandHandler<SetAddress, Result>
{
    public async ValueTask<Result> Handle(SetAddress command, CancellationToken cancellationToken)
    {
        await answers.HoldAsync(cancellationToken);
        if (await branches.HoldAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        // Before anything is asked of the place: nobody confirms a distance that does not matter.
        var now = time.GetUtcNow();
        var today = await days.TodayOfAsync(branch, now, cancellationToken);
        var may = branch.MayBePut(today);
        if (may.IsFailure)
            return may;

        if (await options.FindTypeAsync(branch.Type, cancellationToken) is { HasStops: true })
            return BranchErrors.HasStops;

        var place = await places.PutAsync(
            branch,
            command.Address.Point,
            command.Locality,
            command.ConfirmsDistance,
            cancellationToken
        );
        if (place.IsFailure)
            return place.Error;

        LocalityCode locality = new(place.Value.Locality.Code);
        var before = branch.Locality;
        var set = branch.SetAddress(command.Address, locality, today, now);
        if (set.IsFailure)
            return set;

        // It goes with its branch, whose row is held.
        var schedule = (await schedules.HoldAsync(branch.Id, cancellationToken))!;
        if (branch.FirstLaunchedAt is null)
            schedule.StartIn(place.Value.Zone);
        else
            schedule.MoveTo(place.Value.Zone, isInService: false, time.GetKeptNow());

        // It may have answered for the holidays of the other city already.
        return before == locality
            ? Result.Success
            : await answers.FollowItsCityAsync(new(branch, schedule, HasStops: false), now, cancellationToken);
    }
}
