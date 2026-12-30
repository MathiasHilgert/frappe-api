using Frappe.Branches.Application.Holidays;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.LoadDate;

internal sealed class LoadDateHandler(ScheduleGroups groups, ClosingReasons reasons, AnswersOfADay answers)
    : ICommandHandler<LoadDate, Result<GroupResponse>>
{
    public async ValueTask<Result<GroupResponse>> Handle(LoadDate command, CancellationToken cancellationToken)
    {
        if (await reasons.RefusalOfAsync(command.Date.Reason, cancellationToken) is { } refused)
            return refused;

        await answers.HoldAsync(command.Date.Day, cancellationToken);
        return await groups.EachAsync(
            command.BranchIds,
            (held, now) =>
            {
                var loaded = held.Schedule.Load(command.Date, command.Loading, held.HasStops, held.IsInService, now);
                if (loaded.IsSuccess)
                    answers.ForgetWhatNoLongerStands(held, now);

                return loaded;
            },
            cancellationToken
        );
    }
}
