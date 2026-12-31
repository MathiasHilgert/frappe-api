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
        // Before anything is read: whoever answers, loads a day, creates or deletes a branch waits. Closing or renaming
        // one does not, and may make this fail, with nothing written, and be repeated.
        if (!await rosters.HoldIfThereAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken))
            return Result.Success;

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

        var asked = (await questions.ListFromAsync(today, cancellationToken)).ToList();
        await MarkMovedAsync(asked, working, kept.Value, cancellationToken);
        ForgetWhatNoLongerStands(asked, working, command.AsOf);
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
        from holiday in one.Awaited(kept)
        group one by holiday into waiting
        orderby waiting.Key.Day
        select (waiting.Key, waiting.ToList());

    /// <summary>
    /// Whoever changed the day that an answer left is asked again. It was told then: this is for what somebody missed.
    /// </summary>
    private static void ForgetWhatNoLongerStands(
        List<HolidayQuestion> asked,
        List<Candidate> working,
        DateTimeOffset now
    )
    {
        var changed =
            from question in asked
            where !question.IsGone
            from one in working
            let branch = one.Stored.Branch.Id
            where one.Today <= question.Day
            where question.AnswerOf(branch) is { } said && !one.Stored.Schedule.Stands(question.Holiday, said)
            select (Question: question, Branch: branch);
        foreach (var (question, branch) in changed.ToList())
            question.CountsNoMore(branch, isInService: true, now);
    }

    private async ValueTask MarkMovedAsync(
        List<HolidayQuestion> asked,
        List<Candidate> working,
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

            // One that went to another city meanwhile still has a day to look at.
            var branch = working.Find(one => one.Stored.Branch.Id == schedule.Id)?.Stored.Branch;
            foreach (var question in back)
            {
                if (branch is null || !kept.IsOfAnotherCity(branch.Locality, question.Calendar))
                    schedule.IsKeptAfterAll(question.Holiday);
            }
        }
    }
}
