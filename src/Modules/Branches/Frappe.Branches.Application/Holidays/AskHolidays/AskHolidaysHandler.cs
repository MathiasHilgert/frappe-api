using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Rosters;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Holidays.AskHolidays;

internal sealed class AskHolidaysHandler(
    IBranchReader branches,
    IRosterRepository rosters,
    IHolidayQuestions questions,
    IScheduleRepository schedules,
    HolidaysOfPlaces places,
    ICurrentPrincipal caller
) : ICommandHandler<AskHolidays, Result>
{
    public async ValueTask<Result> Handle(AskHolidays command, CancellationToken cancellationToken)
    {
        var working = (await branches.ListWorkingAsync(cancellationToken))
            .Select(stored => new Candidate(stored, command.AsOf))
            .Where(one => one.IsInService)
            .ToList();
        if (working.Count == 0)
            return Result.Success;

        // One that was answered months ahead may move too, so the whole year is looked at.
        var today = working.Min(one => one.Today);
        var kept = await places.OfAsync(
            working.Select(one => one.Stored.Branch),
            today,
            HolidaysOfPlaces.LastOfTheYear(today),
            cancellationToken
        );
        if (kept.IsFailure)
            return kept.Error;

        await rosters.HoldAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken);
        var asked = (await questions.ListFromAsync(today, cancellationToken)).ToList();
        await MarkMovedAsync(asked, kept.Value, cancellationToken);
        await ForgetWhatNoLongerStandsAsync(asked, working, cancellationToken);
        foreach (var (holiday, waiting) in Near(working, kept.Value))
        {
            var question = asked.Find(one => one.Holiday == holiday);
            if (question is null)
            {
                question = HolidayQuestion.Of(holiday);
                questions.Add(question);
            }

            question.Ask([.. waiting.Select(one => one.Stored.Branch.Id)], waiting.Min(one => one.Today), command.AsOf);
        }

        return Result.Success;
    }

    /// <summary>The holidays of the next days, each with the branches that somebody has to answer for.</summary>
    private static IEnumerable<(Holiday Holiday, List<Candidate> Waiting)> Near(
        List<Candidate> working,
        KeptHolidays kept
    ) =>
        from one in working
        from holiday in kept.In(one.Stored.Branch.Locality).Where(KeptHolidays.IsAsked).Select(KeptHolidays.Of)
        where one.IsNear(holiday) && holiday.WaitsFor(one.Timetable, one.Stored.Branch.Life)
        group one by holiday into waiting
        orderby waiting.Key.Day
        select (waiting.Key, waiting.ToList());

    /// <summary>
    /// Whoever changed by hand the day that an answer left is asked again. Somebody may have answered since the branches were read, and
    /// nobody does now that the row of the business is held: the few that seem changed are read again.
    /// </summary>
    private async ValueTask ForgetWhatNoLongerStandsAsync(
        List<HolidayQuestion> asked,
        List<Candidate> working,
        CancellationToken cancellationToken
    )
    {
        var changed = (
            from question in asked
            where !question.IsGone
            from one in working
            where one.Today <= question.Day && !Stands(question, one.Stored)
            select (Question: question, one.Stored.Branch.Id)
        ).ToList();
        if (changed.Count == 0)
            return;

        var now = (
            await branches.FindAsync([.. changed.Select(one => one.Id).Distinct()], cancellationToken)
        ).ToDictionary(stored => stored.Branch.Id);
        foreach (var (question, id) in changed.Where(one => now.ContainsKey(one.Id)))
        {
            if (!Stands(question, now[id]))
                question.Forget(id);
        }

        static bool Stands(HolidayQuestion question, StoredBranch stored) =>
            question.AnswerOf(stored.Branch.Id) is not { } said || stored.Schedule.Stands(question.Holiday, said);
    }

    private async ValueTask MarkMovedAsync(
        List<HolidayQuestion> asked,
        KeptHolidays kept,
        CancellationToken cancellationToken
    )
    {
        List<HolidayQuestion> moved = [];
        List<HolidayQuestion> back = [];
        foreach (var question in asked.Where(question => kept.Knows(question.Holiday)))
        {
            if (!kept.IsKept(question.Holiday))
            {
                if (question.IsNoLonger(kept.OtherDayOf(question.Holiday)))
                    moved.Add(question);
            }
            else if (question.IsBack())
            {
                back.Add(question);
            }
        }

        BranchId[] answered =
        [
            .. moved.Concat(back).SelectMany(question => question.Replies).Select(reply => reply.BranchId).Distinct(),
        ];
        if (answered.Length == 0)
            return;

        foreach (var schedule in await schedules.HoldAsync(answered, cancellationToken))
        {
            foreach (var question in moved)
                schedule.LookAgainAt(question.Holiday);

            foreach (var question in back)
                schedule.IsKeptAfterAll(question.Holiday);
        }
    }
}
