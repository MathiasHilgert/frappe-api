using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Holidays.AskOneBranch;

internal sealed class AskOneBranchHandler(
    IBranchRepository branches,
    IScheduleRepository schedules,
    IBranchOptions options,
    IBusinessesFacade businesses,
    AnswersInForce answers,
    TimeProvider time
) : ICommandHandler<AskOneBranch, Result>
{
    public async ValueTask<Result> Handle(AskOneBranch command, CancellationToken cancellationToken)
    {
        // Nothing is asked of a business that does not work. The job of every day does, once it is back.
        var business = await businesses.GetAsync(cancellationToken);
        if (business.IsFailure)
            return business.Error;

        if (!business.Value.IsActive)
            return Result.Success;

        await answers.HoldAsync(cancellationToken);

        // By now it may be closed for good, or be in preparation again: nothing is asked of it.
        if (
            await branches.HoldAsync(command.BranchId, cancellationToken)
            is not { Life.State: BranchState.InService } branch
        )
            return Result.Success;

        var schedule = (await schedules.HoldAsync(branch.Id, cancellationToken))!;
        var type = (await options.FindTypeAsync(branch.Type, cancellationToken))!;
        return await answers.FollowItsCityAsync(
            new(branch, schedule, type.HasStops),
            time.GetUtcNow(),
            cancellationToken
        );
    }
}
