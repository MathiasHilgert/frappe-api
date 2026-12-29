using Frappe.Branches.Application.Ports;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Application.Stops;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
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
    TimeProvider time
) : ICommandHandler<ConvertBranch, Result>
{
    public async ValueTask<Result> Handle(ConvertBranch command, CancellationToken cancellationToken)
    {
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
            { FirstStop: { } first, Address: null, Hours: null } when type.HasStops => await GoAsync(
                branch,
                schedule,
                type,
                first,
                command.ConfirmsDistance,
                cancellationToken
            ),
            { FirstStop: null, Address: not null, Hours: not null } when !type.HasStops => await StayAsync(
                branch,
                schedule,
                type,
                command,
                cancellationToken
            ),
            _ => BranchErrors.Together((type.HasStops ? "stop" : "address", BranchErrors.NeededToConvert))!,
        };
    }

    private static bool IsInService(Branch branch) => branch.Life.State is BranchState.InService;

    private async ValueTask<Result> GoAsync(
        Branch branch,
        Schedule schedule,
        BranchType type,
        Stop first,
        bool confirmsDistance,
        CancellationToken cancellationToken
    )
    {
        var now = time.GetKeptNow();
        var city = await stops.AcceptAsync(branch, schedule, first, confirmsDistance, now, cancellationToken);
        if (city.IsFailure)
            return city.Error;

        var today = schedule.AsTimetable(hasStops: false).DayOf(now);
        var converted = branch.BecomeFoodTruck(type.Id, today, now);
        return converted.IsFailure ? converted : schedule.GoTo(first, IsInService(branch), now);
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

        var now = time.GetKeptNow();
        if (!command.Confirms && schedule.StopsAhead(now) is { Count: > 0 } lost)
            return BranchErrors.StopsAreLost(lost.Count);

        var today = schedule.AsTimetable(hasStops: true).DayOf(now);
        var converted = branch.SettleAt(type.Id, address, locality, today, now);
        if (converted.IsFailure)
            return converted;

        var hasWorked = branch.FirstLaunchedAt is not null;
        return schedule.StayAt(hours, place.Value.Zone, hasWorked, IsInService(branch), branch.Offers, now);
    }
}
