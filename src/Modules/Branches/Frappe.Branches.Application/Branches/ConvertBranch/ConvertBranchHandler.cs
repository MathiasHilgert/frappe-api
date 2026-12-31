using Frappe.Branches.Application.Branches.MailBranchMoved;
using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Application.Mails;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Application.Stops;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Schedules;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.ConvertBranch;

internal sealed class ConvertBranchHandler(
    IBranchRepository branches,
    IScheduleRepository schedules,
    IBranchOptions options,
    BranchPlaces places,
    StopPlaces stops,
    DayMoments moments,
    AnswersInForce answers,
    BranchMails mails,
    TimeProvider time
) : ICommandHandler<ConvertBranch, Result>
{
    public async ValueTask<Result> Handle(ConvertBranch command, CancellationToken cancellationToken)
    {
        await answers.HoldAsync(cancellationToken);
        if (await branches.HoldAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        // It goes with its branch, whose row is held.
        var schedule = (await schedules.HoldAsync(branch.Id, cancellationToken))!;
        if (schedule.Version != command.ExpectedScheduleVersion.Value)
            return BranchErrors.ScheduleChanged;

        if (await options.FindTypeAsync(command.Type, cancellationToken) is not { IsRetired: false } type)
            return BranchErrors.Together(("type", BranchTypeCode.Unknown))!;

        var before = (await options.FindTypeAsync(branch.Type, cancellationToken))!;
        if (type.HasStops == before.HasStops)
            return BranchErrors.NothingToConvert;

        return command switch
        {
            { FirstStop: not null, Address: null, Hours: null } when type.HasStops => await GoAsync(
                branch,
                schedule,
                type,
                command,
                cancellationToken
            ),
            { FirstStop: null, Address: not null, Hours: not null } when !type.HasStops => await StayAsync(
                branch,
                schedule,
                type,
                command,
                cancellationToken
            ),
            _ => NotWhatItTakes(command, type.HasStops),
        };
    }

    /// <summary>It names what is missing, and what is of the other kind.</summary>
    private static Error NotWhatItTakes(ConvertBranch command, bool hasStops)
    {
        return BranchErrors.Together(
            ("stop", Unless((command.FirstStop is not null) == hasStops)),
            ("address", Unless((command.Address is not null) != hasStops)),
            ("hours", Unless((command.Hours is not null) != hasStops))
        )!;

        static Error? Unless(bool isRight) => isRight ? null : BranchErrors.NeededToConvert;
    }

    private static bool IsInService(Branch branch) => branch.Life.State is BranchState.InService;

    private async ValueTask<Result> GoAsync(
        Branch branch,
        Schedule schedule,
        BranchType type,
        ConvertBranch command,
        CancellationToken cancellationToken
    )
    {
        var (first, now) = (command.FirstStop!, time.GetUtcNow());
        var city = await stops.AcceptAsync(branch, schedule, first, command.ConfirmsDistance, now, cancellationToken);
        if (city.IsFailure)
            return city.Error;

        var isLost = BranchErrors.PlaceIsLost(branch.Address is not null, schedule.LostOnTheRoad(now));
        if (!command.Confirms && isLost is not null && branch.Life.State is not BranchState.ClosedForGood)
            return isLost;

        var today = schedule.AsTimetable(hasStops: false).DayOf(now);
        var converted = branch.BecomeFoodTruck(type.Id, today, now);
        if (converted.IsFailure)
            return converted;

        var gone = schedule.GoTo(first, IsInService(branch), now);
        if (gone.IsFailure)
            return gone;

        await answers.ForgetWhatNoLongerStandsAsync(schedule, IsInService(branch), today, now, cancellationToken);
        return await answers.FollowItsCityAsync(new(branch, schedule, HasStops: true), now, cancellationToken);
    }

    private async ValueTask<Result> StayAsync(
        Branch branch,
        Schedule schedule,
        BranchType type,
        ConvertBranch command,
        CancellationToken cancellationToken
    )
    {
        var (address, locality, hours) = (command.Address!, command.Locality!.Value, command.Hours!);
        var place = await places.PutAsync(branch, address.Point, locality, command.ConfirmsDistance, cancellationToken);
        if (place.IsFailure)
            return place.Error;

        if (await moments.RefusalOfAsync(hours, schedule, cancellationToken) is { } refused)
            return refused;

        var now = time.GetUtcNow();
        if (!command.Confirms && schedule.StopsAhead(now) is { Count: > 0 } lost)
            return BranchErrors.StopsAreLost(lost.Count);

        var today = schedule.AsTimetable(hasStops: true).DayOf(now);
        var converted = branch.SettleAt(type.Id, address, locality, today, now);
        if (converted.IsFailure)
            return converted;

        var hasWorked = branch.FirstLaunchedAt is not null;
        var stays = schedule.StayAt(
            hours,
            place.Value.Zone,
            hasWorked,
            new() { HasStops = false, IsInService = IsInService(branch) },
            branch.Offers,
            now
        );
        if (stays.IsFailure)
            return stays;

        var asked = await answers.FollowItsCityAsync(new(branch, schedule, HasStops: false), now, cancellationToken);
        if (asked.IsFailure || !IsInService(branch))
            return asked;

        // It has another address, as one that moved.
        return await mails.SendToOwnersAsync(
            (owner, who) => new BranchMovedNotification(branch.Id.Value, owner, who, now),
            cancellationToken
        );
    }
}
