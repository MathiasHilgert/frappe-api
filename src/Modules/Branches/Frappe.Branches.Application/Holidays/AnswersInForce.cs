using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Rosters;
using Frappe.Branches.Domain.Schedules;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Holidays;

/// <summary>
/// What a branch was asked and answered of the holidays ahead, for whoever changes all of it at once: a launch, a move
/// or a conversion.
/// </summary>
internal sealed class AnswersInForce(
    IHolidayQuestions questions,
    IRosterRepository rosters,
    HolidaysOfPlaces places,
    ICurrentPrincipal caller
)
{
    private List<HolidayQuestion>? _ahead;

    /// <summary>Before the branch and its schedule are held, as whoever answers does.</summary>
    public async ValueTask HoldAsync(CancellationToken cancellationToken) =>
        await rosters.HoldIfThereAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken);

    /// <summary>
    /// It is put in service, and nobody heard them until now: tells the ones that stand. The others are forgotten,
    /// since the closure of the branch had ended them for whoever heard them, and what nobody answered is asked again.
    /// </summary>
    /// <param name="schedule">The one of the branch.</param>
    /// <param name="today">The day of work it is there.</param>
    /// <param name="now">The instant.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public async ValueTask TellAsync(
        Schedule schedule,
        DateOnly today,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(schedule);
        foreach (var question in await ListAsync(today, cancellationToken))
        {
            if (question.AnswerOf(schedule.Id) is not { } said)
                question.StartsAgain(schedule.Id);
            else if (schedule.Stands(question.Holiday, said))
                question.TellAnswerOf(schedule.Id, now);
            else
                question.CountsNoMore(schedule.Id, isInService: false, now);
        }
    }

    /// <summary>Its dates changed: the ones that stand no more are forgotten, and others hear it.</summary>
    /// <param name="schedule">The one of the branch.</param>
    /// <param name="isInService">Whether it works, so others heard them.</param>
    /// <param name="today">The day of work it is there.</param>
    /// <param name="now">The instant.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public async ValueTask ForgetWhatNoLongerStandsAsync(
        Schedule schedule,
        bool isInService,
        DateOnly today,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(schedule);
        foreach (var question in await ListAsync(today, cancellationToken))
        {
            if (question.AnswerOf(schedule.Id) is { } said && !schedule.Stands(question.Holiday, said))
                question.CountsNoMore(schedule.Id, isInService, now);
        }
    }

    /// <summary>
    /// It is in another place, or works since now: it has the holidays of its city. The days that it had answered for
    /// one that is not kept there stay loaded, marked for somebody to look at, and the holidays that are near are asked
    /// at once: the next run of the job may be after them.
    /// </summary>
    /// <param name="stored">The branch as it is now, with its schedule held.</param>
    /// <param name="now">The instant.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public async ValueTask<Result> FollowItsCityAsync(
        StoredBranch stored,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(stored);
        var (branch, schedule, _) = stored;
        Candidate candidate = new(stored, now);
        var found = await places.OfAsync(
            [branch],
            candidate.Today,
            HolidaysOfPlaces.LastOfTheYear(candidate.Today),
            cancellationToken
        );
        if (found.IsFailure)
            return found.Error;

        var kept = found.Value;
        var ahead = await ListAsync(candidate.Today, cancellationToken);
        foreach (var question in ahead)
        {
            if (kept.IsOfAnotherCity(branch.Locality, question.Calendar))
            {
                question.IsNotOf(branch.Id, candidate.IsInService, now);
                schedule.LookAgainAt(question.Holiday);
            }
            else if (kept.IsKept(question.Holiday, branch.Locality))
            {
                schedule.IsKeptAfterAll(question.Holiday);
            }
        }

        if (candidate.IsInService)
        {
            foreach (var holiday in candidate.Awaited(kept).ToList())
                QuestionOf(holiday, ahead).AskAlso(branch.Id, candidate.Today, now);
        }

        return Result.Success;
    }

    private HolidayQuestion QuestionOf(Holiday holiday, List<HolidayQuestion> ahead)
    {
        if (ahead.Find(one => one.Holiday == holiday) is { } asked)
            return asked;

        var question = HolidayQuestion.Of(holiday);
        questions.Add(question);
        ahead.Add(question);
        return question;
    }

    /// <summary>They are held with the business, so one read is good for the whole act.</summary>
    private async ValueTask<List<HolidayQuestion>> ListAsync(DateOnly today, CancellationToken cancellationToken) =>
        _ahead ??= [.. await questions.ListFromAsync(today, cancellationToken)];
}
