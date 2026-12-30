using Frappe.Branches.Application.Holidays;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.ClearSpecialDate;

internal sealed class ClearSpecialDateHandler(
    HeldSchedules schedules,
    AnswersOfADay answers,
    HolidaysOfPlaces places,
    TimeProvider time
) : ICommandHandler<ClearSpecialDate, Result>
{
    public async ValueTask<Result> Handle(ClearSpecialDate command, CancellationToken cancellationToken)
    {
        await answers.HoldAsync(command.Date, cancellationToken);
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        var now = time.GetUtcNow();
        var unloaded = held.Value.Schedule.Unload(command.Date, held.Value.IsInService, now);
        if (unloaded.IsFailure)
            return unloaded;

        answers.ForgetWhatNoLongerStands(held.Value, now);
        var kept = await places.OfAsync([held.Value.Branch], command.Date, command.Date, cancellationToken);
        if (kept.IsFailure)
            return kept.Error;

        answers.AskWhatIsLeft(held.Value, kept.Value, now);
        return Result.Success;
    }
}
