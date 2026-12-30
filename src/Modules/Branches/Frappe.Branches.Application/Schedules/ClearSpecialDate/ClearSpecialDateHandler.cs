using Frappe.Branches.Application.Holidays;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.ClearSpecialDate;

internal sealed class ClearSpecialDateHandler(HeldSchedules schedules, AnswersOfADay answers, TimeProvider time)
    : ICommandHandler<ClearSpecialDate, Result>
{
    public async ValueTask<Result> Handle(ClearSpecialDate command, CancellationToken cancellationToken)
    {
        await answers.HoldAsync(command.Date, cancellationToken);
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        var now = time.GetUtcNow();
        var unloaded = held.Value.Schedule.Unload(command.Date, held.Value.IsInService, now);
        if (unloaded.IsSuccess)
            answers.ForgetWhatNoLongerStands(held.Value, now);

        return unloaded;
    }
}
