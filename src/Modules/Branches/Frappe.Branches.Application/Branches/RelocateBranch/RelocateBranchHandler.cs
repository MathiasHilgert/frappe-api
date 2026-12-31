using Frappe.Branches.Application.Branches.MailBranchMoved;
using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Application.Mails;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.RelocateBranch;

internal sealed class RelocateBranchHandler(
    IBranchRepository branches,
    IScheduleRepository schedules,
    IBranchOptions options,
    BranchPlaces places,
    BranchMails mails,
    BranchDays days,
    AnswersInForce answers,
    TimeProvider time
) : ICommandHandler<RelocateBranch, Result>
{
    public async ValueTask<Result> Handle(RelocateBranch command, CancellationToken cancellationToken)
    {
        await answers.HoldAsync(cancellationToken);
        if (await branches.HoldAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        // Before anything is asked of the place: nobody confirms a distance that does not matter.
        var now = time.GetUtcNow();
        var today = await days.TodayOfAsync(branch, now, cancellationToken);
        var may = branch.MayMove(today);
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
        var (before, isThere) = (branch.Locality, branch.IsAt(command.Address, locality));
        var moved = branch.Relocate(command.Address, locality, today, now);
        if (moved.IsFailure)
            return moved;

        // It goes with its branch, whose row is held. Somebody may have been pausing it: what is told is from now on.
        var schedule = (await schedules.HoldAsync(branch.Id, cancellationToken))!;
        schedule.MoveTo(place.Value.Zone, isInService: true, time.GetKeptNow());
        if (isThere)
            return Result.Success;

        if (before != locality)
        {
            var asked = await answers.FollowItsCityAsync(
                new(branch, schedule, HasStops: false),
                now,
                cancellationToken
            );
            if (asked.IsFailure)
                return asked;
        }

        return await mails.SendToOwnersAsync(
            (owner, who) => new BranchMovedNotification(branch.Id.Value, owner, who, now),
            cancellationToken
        );
    }
}
