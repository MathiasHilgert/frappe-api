using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.LaunchBranch;

internal sealed class LaunchBranchHandler(
    IBranchRepository branches,
    IBranchProfileRepository profiles,
    IScheduleRepository schedules,
    IBranchOptions options,
    IBusinessesFacade businesses,
    BranchDays days,
    AnswersInForce answers,
    IAfterCommit afterCommit,
    TimeProvider time
) : ICommandHandler<LaunchBranch, Result>
{
    public async ValueTask<Result> Handle(LaunchBranch command, CancellationToken cancellationToken)
    {
        await answers.HoldAsync(cancellationToken);
        if (await branches.HoldAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        var now = time.GetUtcNow();
        var today = await days.TodayOfAsync(branch, now, cancellationToken);
        var may = branch.MayBeLaunched(today);
        if (may.IsFailure)
            return may;

        var business = await businesses.GetAsync(cancellationToken);
        if (business.IsFailure)
            return business.Error;

        // They go with their branch, whose row is held. Held too, nobody takes its contact or its hours away in between.
        var profile = (await profiles.HoldAsync(branch.Id, cancellationToken))!;
        var schedule = (await schedules.HoldAsync(branch.Id, cancellationToken))!;
        var type = (await options.FindTypeAsync(branch.Type, cancellationToken))!;
        var isFirst = branch.FirstLaunchedAt is null;
        StoredBranch stored = new(branch, schedule, type.HasStops);
        var launched = branch.Launch(
            BranchPresenter.ReadinessOf(new(stored, profile), business.Value, now),
            today,
            now
        );
        if (launched.IsFailure)
            return launched;

        profile.Launch(now);
        schedule.Launch(now);
        await answers.TellAsync(schedule, schedule.AsTimetable(type.HasStops).DayOf(now), now, cancellationToken);
        var asked = await answers.FollowItsCityAsync(stored, now, cancellationToken);
        if (asked.IsFailure)
            return asked;

        if (isFirst)
        {
            var preparation = now - branches.CreatedAt(branch);
            afterCommit.Run(() => BranchesTelemetry.Prepared(preparation));
        }

        return Result.Success;
    }
}
