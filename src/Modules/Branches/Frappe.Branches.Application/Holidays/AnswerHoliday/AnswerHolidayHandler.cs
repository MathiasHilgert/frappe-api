using Frappe.Branches.Application.Ports;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Holidays.AnswerHoliday;

internal sealed class AnswerHolidayHandler(
    IHolidayQuestions questions,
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

        var question = answers.Of(holiday);
        return groups.Each(command.BranchIds, held, (one, now) =>
        {
            var branch = one.Branch.Id;
            if (!kept.Value.IsKept(holiday, one.Branch.Locality))
                return HolidayErrors.Unknown;

            // The same answer again is news when its day was changed by hand meanwhile.
            if (question?.AnswerOf(branch) is { } said && !one.Schedule.Stands(holiday, said))
                question.Forget(branch);

            var loaded = one.Schedule.Answer(holiday, command.Plan, one.HasStops, one.IsInService, now);
            if (loaded.IsFailure)
                return loaded;

            if (command.Answer is not HolidayAnswer.AsUsual)
                answers.ForgetAsUsual(branch, holiday);

            (question ??= Begin(holiday)).Answer(branch, command.Answer, one.IsInService, now);
            return loaded;
        });
    }

    /// <summary>Nobody was asked for it yet: it is answered months ahead.</summary>
    private HolidayQuestion Begin(Holiday holiday)
    {
        var question = HolidayQuestion.Of(holiday);
        questions.Add(question);
        return question;
    }
}
