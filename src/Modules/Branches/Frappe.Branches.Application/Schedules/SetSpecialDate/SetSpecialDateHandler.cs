using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Domain.Schedules;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.SetSpecialDate;

internal sealed class SetSpecialDateHandler(
    HeldSchedules schedules,
    ClosingReasons reasons,
    AnswersOfADay answers,
    TimeProvider time
) : ICommandHandler<SetSpecialDate, Result>
{
    public async ValueTask<Result> Handle(SetSpecialDate command, CancellationToken cancellationToken)
    {
        await answers.HoldAsync(command.Date.Day, cancellationToken);
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        if (await reasons.RefusalOfAsync(command.Date.Reason, cancellationToken) is { } refused)
            return refused;

        var schedule = held.Value.Schedule;
        var now = time.GetUtcNow();
        var loaded = schedule.Load(command.Date, Loading.Replaces, held.Value.Scheduled, now);
        if (loaded.IsSuccess)
            answers.ForgetWhatNoLongerStands(held.Value, now);

        return loaded;
    }
}
