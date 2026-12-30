using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Holidays.AnswerHoliday;

internal sealed class AnswerHolidayHandler(
    AnswersOfADay answers,
    HeldSchedules schedules,
    HolidaysOfPlaces places,
    ScheduleGroups groups
) : ICommandHandler<AnswerHoliday, Result<GroupResponse>>
{
    public async ValueTask<Result<GroupResponse>> Handle(AnswerHoliday command, CancellationToken cancellationToken)
    {
        var holiday = command.Holiday;
        await answers.HoldAsync(holiday.Day, cancellationToken);
        var held = await schedules.HoldAsync(command.BranchIds, cancellationToken);

        // Only once they are held is it known where they are: whoever moves one of them holds its schedule too.
        List<Branch> named = [.. held.Values.Where(one => one.IsSuccess).Select(one => one.Value.Branch)];
        var kept = await places.OfAsync(named, holiday.Day, holiday.Day, cancellationToken);
        if (kept.IsFailure)
            return kept.Error;

        // With one that cannot answer at all, each is told its own reason, as in any other group.
        if (named.Count == held.Count && !kept.Value.IsKept(holiday))
            return HolidayErrors.Unknown;

        return groups.Each(command.BranchIds, held, (one, now) =>
        {
            var branch = one.Branch.Id;
            if (!kept.Value.IsKept(holiday, one.Branch.Locality))
                return HolidayErrors.Unknown;

            var loaded = one.Schedule.Answer(
                holiday,
                command.Plan,
                command.Loading,
                one.HasStops,
                one.IsInService,
                now
            );
            if (loaded.IsFailure)
                return loaded;

            answers.ForgetWhatNoLongerStands(one, now, holiday);
            answers.Of(holiday).Answer(branch, command.Answer, one.IsInService, now);
            answers.AskWhatIsLeft(one, kept.Value, now);
            return loaded;
        });
    }
}
