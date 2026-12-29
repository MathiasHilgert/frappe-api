using Frappe.Branches.Application.Branches.MailBranchMoved;
using Frappe.Branches.Application.Mails;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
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
    TimeProvider time
) : ICommandHandler<RelocateBranch, Result>
{
    public async ValueTask<Result> Handle(RelocateBranch command, CancellationToken cancellationToken)
    {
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

        var before = (branch.Address, branch.Locality);
        var moved = branch.Relocate(command.Address, new(place.Value.Locality.Code), today, now);
        if (moved.IsFailure)
            return moved;

        // It goes with its branch, whose row is held. Somebody may have been pausing it: what is told is from now on.
        var schedule = (await schedules.HoldAsync(branch.Id, cancellationToken))!;
        schedule.MoveTo(place.Value.Zone, isInService: true, time.GetKeptNow());
        if (before == (branch.Address, branch.Locality))
            return Result.Success;

        return await mails.SendToOwnersAsync(
            (owner, who) => new BranchMovedNotification(branch.Id.Value, owner, who, now),
            cancellationToken
        );
    }
}
