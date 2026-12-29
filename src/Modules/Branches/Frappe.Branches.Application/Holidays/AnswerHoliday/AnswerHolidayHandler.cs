using Frappe.Branches.Application.Ports;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Rosters;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Holidays.AnswerHoliday;

internal sealed class AnswerHolidayHandler(
    IBranchReader branches,
    IRosterRepository rosters,
    IHolidayQuestions questions,
    HolidaysOfPlaces places,
    ScheduleGroups groups,
    ICurrentPrincipal caller
) : ICommandHandler<AnswerHoliday, Result<GroupResponse>>
{
    public async ValueTask<Result<GroupResponse>> Handle(AnswerHoliday command, CancellationToken cancellationToken)
    {
        var holiday = command.Holiday;
        var named = await branches.FindBranchesAsync(command.BranchIds, cancellationToken);
        var kept = await places.OfAsync(named.Select(one => one.Branch), holiday.Day, holiday.Day, cancellationToken);
        if (kept.IsFailure)
            return kept.Error;

        // Whoever names no branch of theirs is told so branch by branch, as in any other group.
        if (named.Count > 0 && !kept.Value.IsKept(holiday))
            return HolidayErrors.Unknown;

        HolidayQuestion? question = null;
        if (named.Count > 0)
        {
            await rosters.HoldAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken);
            question = await questions.FindAsync(holiday, cancellationToken);
        }

        return await groups.EachAsync(
            command.BranchIds,
            (held, now) =>
            {
                // One that moved to another city a moment ago is not among the ones that were asked for.
                if (!kept.Value.IsKept(holiday, held.Branch.Locality))
                    return HolidayErrors.Unknown;

                // The same answer again is news when its day was changed by hand meanwhile.
                if (question?.AnswerOf(held.Branch.Id) is { } said && !held.Schedule.Stands(holiday, said))
                    question.Forget(held.Branch.Id);

                var loaded = held.Schedule.Answer(holiday, command.Plan, held.HasStops, held.IsInService, now);
                if (loaded.IsSuccess)
                    (question ??= Begin(holiday)).Answer(held.Branch.Id, command.Answer, held.IsInService, now);

                return loaded;
            },
            cancellationToken
        );
    }

    /// <summary>Nobody was asked for it yet: it is answered months ahead.</summary>
    private HolidayQuestion Begin(Holiday holiday)
    {
        var question = HolidayQuestion.Of(holiday);
        questions.Add(question);
        return question;
    }
}
